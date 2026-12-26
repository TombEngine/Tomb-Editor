using Microsoft.Extensions.DependencyInjection;
using TombLib.Workbench.DependencyInjection;

namespace TombLib.Workbench.Tests.DependencyInjection;

/// <summary>
/// The scope of a session: each session resolves itself from its own scope, a scope made for another kind of session or for none refuses, and a session that cannot be made leaves
/// no scope behind.
/// </summary>
[TestClass]
public sealed class SessionScopeExtensionsTests
{
    [TestMethod]
    public void EachScopeResolvesItsOwnSession_AndAScopeOfAnotherKindOrOfNoneRefuses()
    {
        using ServiceProvider services = CreateServices();
        var scopes = services.GetRequiredService<IServiceScopeFactory>();

        var first = scopes.CreateSession(scope => new Document(scope));
        var second = scopes.CreateSession(scope => new Document(scope));
        var editor = scopes.CreateSession(scope => new Editor(scope));
        using IServiceScope plain = scopes.CreateScope();

        Assert.AreSame(first, first.Scope.ServiceProvider.GetRequiredService<Document>());
        Assert.AreSame(second, second.Scope.ServiceProvider.GetRequiredService<Document>());
        Assert.ThrowsException<InvalidOperationException>(() => editor.Scope.ServiceProvider.GetRequiredService<Document>(), "A scope of another kind of session holds no document.");
        Assert.ThrowsException<InvalidOperationException>(() => plain.ServiceProvider.GetRequiredService<Document>(), "A scope of no session holds no document.");
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<Document>(), "The root holds no session.");
    }

    [TestMethod]
    public void ASessionThatCannotBeMade_DisposesItsScope()
    {
        using ServiceProvider services = CreateServices(static collection => collection.AddScoped<Part>());
        Part? part = null;

        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<IServiceScopeFactory>().CreateSession<Document>(scope =>
        {
            part = scope.ServiceProvider.GetRequiredService<Part>();

            throw new InvalidOperationException("The document cannot be read.");
        }));

        Assert.IsNotNull(part);
        Assert.IsTrue(part.IsDisposed);
    }

    private static ServiceProvider CreateServices(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection().AddSessionSlot<Document>().AddSessionSlot<Editor>();

        configure?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private sealed record Document(IServiceScope Scope);

    private sealed record Editor(IServiceScope Scope);

    private sealed class Part : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
            => IsDisposed = true;
    }
}

#nullable enable

using Microsoft.Extensions.DependencyInjection;
using TombEditor.Sessions;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Gives a command group of a test cores that are made with a service of the test, in place of the cores that the level session of the editor makes.</summary>
internal static class OwnCores
{
    /// <summary>Registers cores that are made once, with the services of the open level and those of the test.</summary>
    /// <typeparam name="TService">What the command group asks the open level for.</typeparam>
    /// <typeparam name="TImplementation">The cores.</typeparam>
    /// <param name="services">The service collection of the command host.</param>
    /// <param name="workspace">The workspace.</param>
    /// <param name="own">The services of the test, which the constructor of the cores takes.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddCoresWith<TService, TImplementation>(this IServiceCollection services, Workspace workspace, params object[] own)
        where TService : class where TImplementation : class, TService
        => services.AddSingleton<ICurrent<TService>>(new Handle<TService>(ActivatorUtilities.CreateInstance<TImplementation>(workspace.Get<LevelSession>().Services, own)));

    private sealed record Handle<T>(T Value) : ICurrent<T> where T : class;
}

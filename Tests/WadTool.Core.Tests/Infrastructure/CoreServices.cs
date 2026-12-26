using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombLib.Wad;
using WadTool.Composition;

namespace WadTool.Tests.Infrastructure;

/// <summary>The registrations of WadTool.Core in a container that checks scopes, and a recorder of the messages that they send.</summary>
internal static class CoreServices
{
    /// <summary>Builds the messenger, the wad sessions and the editor sessions, with the registrations of a test on top.</summary>
    /// <param name="register">Registers what the test adds, or <see langword="null"/> for nothing.</param>
    /// <returns>The container, which validates scopes and every registration when it is built.</returns>
    public static ServiceProvider Create(Action<IServiceCollection>? register = null)
    {
        var services = new ServiceCollection()
            .AddWadToolMessenger()
            .AddWadSessionServices()
            .AddEditorSessionServices();

        register?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>Collects every message of a type that the messenger of the container sends from now on.</summary>
    /// <typeparam name="TMessage">The message.</typeparam>
    /// <param name="services">The container.</param>
    /// <returns>The messages, in the order they were sent.</returns>
    public static List<TMessage> Record<TMessage>(IServiceProvider services) where TMessage : class
    {
        var messages = new List<TMessage>();

        services.GetRequiredService<IMessenger>().Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }

    /// <summary>Makes a wad that holds one static mesh.</summary>
    /// <param name="id">The slot of the static.</param>
    /// <returns>The wad.</returns>
    public static Wad2 WadWith(WadStaticId id)
    {
        var wad = new Wad2();

        wad.Statics.Add(id, new WadStatic(id));

        return wad;
    }

    /// <summary>Makes a wad that holds one moveable.</summary>
    /// <param name="id">The slot of the moveable.</param>
    /// <returns>The wad.</returns>
    public static Wad2 WadWith(WadMoveableId id)
    {
        var wad = new Wad2();

        wad.Moveables.Add(id, new WadMoveable(id));

        return wad;
    }
}

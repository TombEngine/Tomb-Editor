using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.OperationTracking;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;

namespace TombLib.Workbench.DependencyInjection;

/// <summary>
/// Registers the neutral workbench services. The Nickelony libraries ship no registration helpers, so these are ours.
/// </summary>
public static class WorkbenchServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="CommandHost"/> and the services that it owns: the catalog, the runner and the operation tracker.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">
    /// Creates the options of the host, or <see langword="null"/> to take the registered <see cref="IUiDispatcher"/>, if any.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// The host registers the commands of every <see cref="ICommandContributor"/> when it is first resolved, so a slice that lives
    /// as long as the application adds its commands with <see cref="AddCommandContributor{TContributor}"/> and never touches the host.
    /// </para>
    /// <para>
    /// A slice that lives for one opened project is not a contributor: contributors are singletons, resolved inside the host's own
    /// factory, and a scoped service captured there would outlive its scope. Such a slice registers its commands with
    /// <see cref="CommandHost.Register(string, System.Collections.Generic.IEnumerable{Nickelony.Toolkit.Commands.CommandDescriptor})"/>
    /// when its scope starts and disposes the returned handle with the scope, and declares the default keys of all its commands up
    /// front with <see cref="AddKeyBindingContributor{TContributor}"/> (the key catalog is fixed when it is created).
    /// </para>
    /// </remarks>
    public static IServiceCollection AddWorkbenchCommands(this IServiceCollection services, Func<IServiceProvider, CommandHostOptions>? configure = null)
    {
        services.TryAddSingleton(provider => CreateHost(provider, configure));
        services.TryAddSingleton<ICommandCatalog>(provider => provider.GetRequiredService<CommandHost>().Catalog);
        services.TryAddSingleton(provider => provider.GetRequiredService<CommandHost>().Catalog);
        services.TryAddSingleton(provider => provider.GetRequiredService<CommandHost>().Runner);
        services.TryAddSingleton(provider => provider.GetRequiredService<CommandHost>().OperationTracker);

        return services;
    }

    /// <summary>
    /// Registers a slice or module that contributes commands to the <see cref="CommandHost"/>.
    /// </summary>
    /// <typeparam name="TContributor">The contributor type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddCommandContributor<TContributor>(this IServiceCollection services)
        where TContributor : class, ICommandContributor
    {
        services.AddSingleton<ICommandContributor, TContributor>();

        return services;
    }

    /// <summary>
    /// Registers the factory of the key bindings, which the composition root awaits once before it shows the window.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="overridesPath">The full path of the JSON file that stores the user's shortcut overrides.</param>
    /// <param name="overridesStore">
    /// Makes the store that reads and writes that file, or <see langword="null"/> for the JSON store of the toolkit. An application whose file more than one process can write gives a store that
    /// takes a lock around its saves.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// An <see cref="IEditorFocusProbe"/> must be registered too: the UI half supplies it. Slices declare their bindings with
    /// <see cref="AddKeyBindingContributor{TContributor}"/>. One chord belongs to one command across every contributor and both tiers
    /// (see <see cref="WorkbenchKeyBindings"/>); two declarations of a chord fail the first <see cref="WorkbenchKeyBindingsFactory.GetAsync"/>
    /// with an exception that names both commands, so a test that composes the full set of declarations finds it before a user does.
    /// </remarks>
    public static IServiceCollection AddWorkbenchKeyBindings(this IServiceCollection services, string overridesPath, Func<IServiceProvider, IKeyBindingOverrideStore>? overridesStore = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overridesPath);

        services.TryAddSingleton(provider => new WorkbenchKeyBindingsFactory(
            provider.GetRequiredService<CommandHost>(),
            provider.GetServices<IKeyBindingContributor>(),
            provider.GetRequiredService<IEditorFocusProbe>(),
            overridesPath,
            provider.GetService<IUiDispatcher>(),
            provider.GetService<ILogger<WorkbenchKeyBindings>>(),
            overridesStore?.Invoke(provider)));

        return services;
    }

    /// <summary>
    /// Registers a slice or module that declares key bindings.
    /// </summary>
    /// <typeparam name="TContributor">The contributor type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// A contributor is a singleton and declares the keys of every command of its slice, including the commands of a module that
    /// registers them later through <see cref="CommandHost.Register(string, System.Collections.Generic.IEnumerable{Nickelony.Toolkit.Commands.CommandDescriptor})"/>.
    /// </remarks>
    public static IServiceCollection AddKeyBindingContributor<TContributor>(this IServiceCollection services)
        where TContributor : class, IKeyBindingContributor
    {
        services.AddSingleton<IKeyBindingContributor, TContributor>();

        return services;
    }

    /// <summary>
    /// Registers the <see cref="PaletteHost"/> alone, for an application that opens the palette with a command of its own and keys of its own, so it takes none of the commands and default keys of
    /// <see cref="AddWorkbenchPalette"/> (whose chords, such as Ctrl+T, may belong to a command of the application).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">
    /// Creates the options of the palette, or <see langword="null"/> to take a registered <see cref="Surfaces.ICommandTextProvider"/>, if any.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>The palette is created on first use, on the UI thread. The host lists the commands of the <see cref="CommandHost"/>, so the application registers that first (<see cref="AddWorkbenchCommands"/>).</remarks>
    public static IServiceCollection AddPaletteHost(this IServiceCollection services, Func<IServiceProvider, PaletteHostOptions>? configure = null)
    {
        services.TryAddSingleton(provider => new PaletteHost(
            provider.GetRequiredService<CommandHost>(),
            configure?.Invoke(provider) ?? new PaletteHostOptions { Text = provider.GetService<Surfaces.ICommandTextProvider>() },
            provider.GetServices<IPaletteModeContributor>(),
            provider.GetService<ILogger<PaletteHost>>()));

        return services;
    }

    /// <summary>
    /// Registers the <see cref="PaletteHost"/> with the commands and default keys that open each palette mode.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">
    /// Creates the options of the palette, or <see langword="null"/> to take a registered <see cref="Surfaces.ICommandTextProvider"/>, if any.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The palette is created on first use, on the UI thread. The texts of its commands are a registered <see cref="PaletteCommandLabels"/>, if any. A slice offers a mode with <see cref="AddPaletteModeContributor{TContributor}"/>
    /// or, for a module that activates per project, <see cref="PaletteHost.AddMode"/>.
    /// </remarks>
    public static IServiceCollection AddWorkbenchPalette(this IServiceCollection services, Func<IServiceProvider, PaletteHostOptions>? configure = null)
    {
        services.AddPaletteHost(configure);

        // One instance contributes both the commands and the keys, so the three registrations are made together, once.
        if (!services.Any(static descriptor => descriptor.ServiceType == typeof(PaletteCommands)))
        {
            services.AddSingleton(provider => new PaletteCommands(() => provider.GetRequiredService<PaletteHost>(), provider.GetService<PaletteCommandLabels>()));
            services.AddSingleton<ICommandContributor>(provider => provider.GetRequiredService<PaletteCommands>());
            services.AddSingleton<IKeyBindingContributor>(provider => provider.GetRequiredService<PaletteCommands>());
        }

        return services;
    }

    /// <summary>
    /// Registers a slice that supplies palette modes when the <see cref="PaletteHost"/> is created.
    /// </summary>
    /// <typeparam name="TContributor">The contributor type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddPaletteModeContributor<TContributor>(this IServiceCollection services)
        where TContributor : class, IPaletteModeContributor
    {
        services.AddSingleton<IPaletteModeContributor, TContributor>();

        return services;
    }

    /// <summary>
    /// Registers the <see cref="AgentBridgeHost"/>, which stays off until something calls <see cref="AgentBridgeHost.Start"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="allowRule">
    /// Creates the rule that lists the commands an agent may reach. There is no default: the bridge reaches nothing the host did not list.
    /// </param>
    /// <param name="configure">Creates the options of the bridge, or <see langword="null"/> for the defaults.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The host needs an <see cref="IAgentApprovalPrompt"/> to start (the WPF half registers one); without it <see cref="AgentBridgeHost.Start"/>
    /// refuses. Registering the host starts nothing: the bridge is off by default.
    /// </remarks>
    public static IServiceCollection AddAgentBridge(
        this IServiceCollection services,
        Func<IServiceProvider, AgentAllowRule> allowRule,
        Func<IServiceProvider, AgentBridgeOptions>? configure = null)
    {
        services.TryAddSingleton(provider => new AgentBridgeHost(
            provider.GetRequiredService<CommandHost>(),
            allowRule(provider),
            provider.GetService<IAgentApprovalPrompt>(),
            configure?.Invoke(provider),
            provider.GetService<ILogger<AgentBridgeHost>>()));

        return services;
    }

    private static CommandHost CreateHost(IServiceProvider provider, Func<IServiceProvider, CommandHostOptions>? configure)
    {
        CommandHostOptions options = configure?.Invoke(provider) ?? new CommandHostOptions { Dispatcher = provider.GetService<IUiDispatcher>() };
        var host = new CommandHost(options, provider.GetService<ILogger<CommandHost>>());

        foreach (ICommandContributor contributor in provider.GetServices<ICommandContributor>())
            host.Register(contributor);

        return host;
    }
}

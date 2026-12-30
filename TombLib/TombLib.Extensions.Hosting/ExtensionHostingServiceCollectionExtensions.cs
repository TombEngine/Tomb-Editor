using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Registers the host of the extensions of a program.
/// </summary>
public static class ExtensionHostingServiceCollectionExtensions
{
    /// <summary>
    /// Registers what finds the extensions, starts them and gives them the services that every program has. The host finds and starts nothing by itself.
    /// </summary>
    /// <param name="services">
    /// The service collection. The program registers beside it its <see cref="ExtensionEnvironment"/>, <see cref="IExtensionMessages"/> and <see cref="IExtensionSettings"/>, an
    /// <see cref="IProgramActivity"/> when it can be busy, an <see cref="ExtensionService"/> for each service that only it has, and
    /// the values of its commands with <see cref="AddProgramCommandValues"/>.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionHosting(this IServiceCollection services)
    {
        services.TryAddSingleton(static provider => new ExtensionLogs(provider.GetService<ILoggerFactory>()));
        services.TryAddSingleton<ExtensionRuns>();
        services.TryAddSingleton<ExtensionButtons>();
        services.TryAddSingleton<ExtensionQuestions>();
        services.TryAddSingleton<ExtensionNotices>();
        services.TryAddSingleton<ExtensionProgram>();
        services.TryAddSingleton<IProgram>(static provider => provider.GetRequiredService<ExtensionProgram>());
        services.TryAddSingleton<IProgramCommands>(static provider => new ProgramCommands(
            provider.GetRequiredService<ExtensionProgram>(), provider.GetRequiredService<CommandHost>, provider.GetRequiredService<ExtensionCommands>,
            provider.GetService<ILogger<ProgramCommands>>(), provider.GetRequiredService<ExtensionRuns>(), provider.GetService<IProgramActivity>(),
            provider.GetRequiredService<ExtensionEnvironment>().OffersCommand,
            provider.GetServices<CommandValuesSource>().SelectMany(source => source.Get(provider))));
        services.TryAddSingleton<CommandStateRequests>();
        services.TryAddSingleton<ICommandStates>(static provider => provider.GetRequiredService<CommandStateRequests>());
        services.TryAddSingleton<ExtensionStatusItems>();
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<ExtensionStatusItems>().For(extension)));
        services.TryAddSingleton<ExtensionServicesFactory>();
        services.TryAddSingleton<ExtensionStarter>();
        services.TryAddSingleton<ExtensionInstaller>();
        services.TryAddSingleton<ExtensionStartMarks>();
        services.TryAddSingleton<ExtensionHost>();
        services.TryAddSingleton(static provider => new ExtensionCommands(provider.GetRequiredService<ExtensionHost>().Running, provider.GetService<IPanelCommands>()));

        return services;
    }

    /// <summary>
    /// Registers the values that commands of the program take from an extension.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="getValues">Gets them, once.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddProgramCommandValues(this IServiceCollection services, Func<IServiceProvider, IEnumerable<ProgramCommandValues>> getValues)
        => services.AddSingleton(new CommandValuesSource(getValues));

    /// <summary>
    /// Registers what brings the commands of the extensions to the command host and to the key bindings.
    /// </summary>
    /// <param name="services">The service collection, with <see cref="AddExtensionHosting"/> and the command host.</param>
    /// <param name="getProgramKeys">Gets what declares the keys of the commands of the program, which come before those of the extensions.</param>
    /// <param name="canUseKey">Tells whether the program lets a command have a key, or <see langword="null"/> when a command can have every key.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionCommands(this IServiceCollection services, Func<IServiceProvider, IEnumerable<IKeyBindingContributor>> getProgramKeys, Func<KeyStroke, bool>? canUseKey = null)
    {
        services.AddCommandContributor<ExtensionCommandContributor>();
        services.AddSingleton<IKeyBindingContributor>(provider => new ExtensionKeyContributor(
            provider.GetRequiredService<ExtensionCommands>(), getProgramKeys(provider), canUseKey, provider.GetService<ILogger<ExtensionKeyContributor>>()));

        return services;
    }

    private sealed record CommandValuesSource(Func<IServiceProvider, IEnumerable<ProgramCommandValues>> Get);
}

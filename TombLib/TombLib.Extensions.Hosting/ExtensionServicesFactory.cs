using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Makes the services that the constructor of an extension can name. They are apart from the container of the program, so an extension gets what the libraries of the extensions name, what
/// the extensions that it uses share, and nothing else.
/// </summary>
/// <param name="environment">Where the files of the extensions are, and the language of the program.</param>
/// <param name="program">Tells about the program.</param>
/// <param name="commands">Runs the commands of the program.</param>
/// <param name="states">Has the program ask for the state of commands again.</param>
/// <param name="messages">Shows messages to the user.</param>
/// <param name="settings">Holds the options.</param>
/// <param name="programServices">The services that only this program has.</param>
/// <param name="notices">Calls the extensions.</param>
/// <param name="questions">Asks the questions of the extensions.</param>
/// <param name="logs">Has the logs of the extensions.</param>
/// <param name="runs">Knows which extension runs a command.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to call them on the thread of the caller.</param>
public sealed class ExtensionServicesFactory(
    ExtensionEnvironment environment, IProgram program, IProgramCommands commands, ICommandStates states, IExtensionMessages messages, IExtensionSettings settings,
    IEnumerable<ExtensionService> programServices, ExtensionNotices notices, ExtensionQuestions questions, ExtensionLogs logs, ExtensionRuns runs, IUiDispatcher? dispatcher = null)
{
    /// <summary>
    /// Makes the services of one extension.
    /// </summary>
    /// <param name="folder">The full path of the folder of the extension.</param>
    /// <param name="manifest">What the description file of the extension says.</param>
    /// <param name="shares">What the extensions that it uses share.</param>
    /// <param name="runSettings">What keeps its options when they are not stored (<see cref="CreateRunSettings"/>), or <see langword="null"/>.</param>
    /// <returns>The services.</returns>
    public IServiceProvider Create(string folder, ExtensionManifest manifest, IEnumerable<ExtensionShare> shares, RunSettings? runSettings = null)
    {
        var services = new Dictionary<Type, object>
        {
            [typeof(IProgram)] = program,
            [typeof(IProgramCommands)] = new OwnProgramCommands(commands, runs, manifest.Id),
            [typeof(ICommandStates)] = states,
            [typeof(IExtensionLog)] = logs.For(manifest.Id),
            [typeof(IExtensionMessages)] = new ExtensionMessages(messages, manifest.Name),
            [typeof(IExtensionQuestions)] = questions.For(manifest.Name),
            [typeof(IExtensionOptions)] = new ExtensionOptions(runSettings ?? settings, manifest.Id, notices, dispatcher),
            [typeof(IExtensionTexts)] = new ExtensionTexts(folder, environment.GetLanguage),
            [typeof(IExtensionFiles)] = new ExtensionFiles(folder, Path.Combine(environment.DataFolder, manifest.Id))
        };

        foreach (ExtensionService service in programServices)
            services.Add(service.Type, service.GetFor(manifest));

        foreach ((Type type, object service) in shares.SelectMany(static share => share.Services))
            services.Add(type, service);

        return new Services(services);
    }

    /// <summary>
    /// Makes what keeps the options of an extension of the command line.
    /// </summary>
    /// <returns>The settings.</returns>
    public RunSettings CreateRunSettings()
        => new(settings);

    private sealed class Services(IReadOnlyDictionary<Type, object> services) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => services.GetValueOrDefault(serviceType);
    }
}

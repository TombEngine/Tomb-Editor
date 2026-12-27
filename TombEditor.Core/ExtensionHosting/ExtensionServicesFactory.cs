using System;
using System.Collections.Generic;
using System.IO;
using TombEditor.Extensions;
using TombEditor.Notifications;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Makes the services that the editor gives to an extension. They are apart from the container of the editor, so an extension gets what the library of the extensions names and nothing else.
/// </summary>
/// <param name="openLevel">Tells about the open level.</param>
/// <param name="history">Tells what happened to the open level.</param>
/// <param name="builds">Tells when a level was built.</param>
/// <param name="states">Has the editor ask for the state of commands again.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="settings">Holds the options.</param>
/// <param name="environment">Where the files of the extensions are, and the language of the editor.</param>
public sealed class ExtensionServicesFactory(IOpenLevel openLevel, ILevelHistory history, ILevelBuilds builds, ICommandStates states, INotificationService notifications, ISettings settings, ExtensionEnvironment environment)
{
    /// <summary>
    /// Makes the services of one extension.
    /// </summary>
    /// <param name="folder">The full path of the folder of the extension.</param>
    /// <param name="manifest">What the description file of the extension says.</param>
    /// <returns>The services.</returns>
    public IServiceProvider Create(string folder, ExtensionManifest manifest)
        => new Services(new Dictionary<Type, object>
        {
            [typeof(IOpenLevel)] = openLevel,
            [typeof(ILevelHistory)] = history,
            [typeof(ILevelBuilds)] = builds,
            [typeof(ICommandStates)] = states,
            [typeof(IExtensionMessages)] = new ExtensionMessages(notifications, manifest.Name),
            [typeof(IExtensionOptions)] = new ExtensionOptions(settings, manifest.Id),
            [typeof(IExtensionTexts)] = new ExtensionTexts(folder, environment.GetLanguage),
            [typeof(IExtensionFiles)] = new ExtensionFiles(folder, Path.Combine(environment.DataFolder, manifest.Id))
        });

    private sealed class Services(IReadOnlyDictionary<Type, object> services) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => services.GetValueOrDefault(serviceType);
    }
}

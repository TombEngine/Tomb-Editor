using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The user file of the studio settings, under the configuration folder of the application (plan T43). One per application.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="logger">The logger.</param>
internal sealed class UserSettingsStore(string filePath, ILogger logger) : JsonSettingsStore(filePath, prepareWrite: null, logger);

/// <summary>
/// The file of the settings that belong to the Windows account (plan phase 10, phase 9 review 9): the agent bridge, which a portable or zipped TombIDE must never carry in. It is in the
/// application data folder of the account, not in the configuration folder of the installation.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="logger">The logger.</param>
internal sealed class AccountSettingsStore(string filePath, ILogger logger) : JsonSettingsStore(filePath, prepareWrite: null, logger);

/// <summary>
/// The project file of the studio settings, <c>.tide\settings.json</c> (plan T43, T46): shareable and hand-edited. One per opened project.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="prepareWrite">Runs before a write, so the state folder exists, is hidden and ignored first.</param>
/// <param name="logger">The logger.</param>
internal sealed class ProjectSettingsStore(string filePath, Func<CancellationToken, Task>? prepareWrite, ILogger logger) : JsonSettingsStore(filePath, prepareWrite, logger);

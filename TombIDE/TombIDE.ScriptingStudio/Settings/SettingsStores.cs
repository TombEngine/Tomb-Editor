using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The user file of the studio settings, under the configuration folder of the application. One per application.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="logger">The logger.</param>
internal sealed class UserSettingsStore(string filePath, ILogger logger) : WorkbenchSettingsStore(filePath, prepareWrite: null, logger);

/// <summary>
/// The project file of the studio settings, <c>.tide\settings.json</c>: shareable and hand-edited. One per opened project.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="prepareWrite">Runs before a write, so the state folder exists, is hidden and ignored first.</param>
/// <param name="logger">The logger.</param>
internal sealed class ProjectSettingsStore(string filePath, Func<CancellationToken, Task>? prepareWrite, ILogger logger) : WorkbenchSettingsStore(filePath, prepareWrite, logger);

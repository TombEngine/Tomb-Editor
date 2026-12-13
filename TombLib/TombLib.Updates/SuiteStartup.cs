using NLog;
using System;
using Velopack;

namespace TombLib.Updates;

/// <summary>
/// The start-up code of Velopack, which every shipped executable runs first thing in its <c>Main</c>.
/// </summary>
/// <remarks>
/// Velopack starts the main executable (<c>TombEditor.exe</c>) with its own switches after an install, an update and before an uninstall; the hooks
/// here run then and the process ends. Every other start goes on as usual. A start outside an install (a build folder) does nothing.
/// </remarks>
public static class SuiteStartup
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Runs the start-up code of Velopack. A hook of the main executable ends the process.
    /// </summary>
    /// <param name="args">The command line of the process.</param>
    public static void Run(string[] args)
    {
        try
        {
            VelopackApp.Build()
                .SetArgs(args)
                .OnAfterInstallFastCallback(_ => SuiteShellIntegration.Register(AppContext.BaseDirectory))
                .OnAfterUpdateFastCallback(_ => SuiteShellIntegration.Register(AppContext.BaseDirectory))
                .OnBeforeUninstallFastCallback(_ => SuiteShellIntegration.Unregister(AppContext.BaseDirectory))
                .Run();
        }
        catch (Exception exception)
        {
            // An install that Velopack cannot read must not keep the tool from starting; the update check reports it later.
            s_logger.Error(exception, "The start-up code of the updater failed.");
        }
    }
}

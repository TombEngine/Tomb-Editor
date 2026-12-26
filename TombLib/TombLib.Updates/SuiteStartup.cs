using NLog;
using System;
using System.IO;
using Velopack;
using Velopack.Locators;

namespace TombLib.Updates;

/// <summary>
/// The start-up code of Velopack, which every shipped executable runs first thing in its <c>Main</c>:
/// <c>SuiteStartup.Configure(VelopackApp.Build(), SuiteApp.WadTool, args).Run();</c>
/// </summary>
/// <remarks>
/// <para>
/// Velopack starts the main executable (<c>TombEditor.exe</c>) with its own switches after an install, an update and before an uninstall; the hooks
/// here run then and the process ends. Every other start goes on as usual. A start outside an install (a build folder) does nothing.
/// </para>
/// <para>
/// The call to <see cref="VelopackApp.Run"/> stays in the <c>Main</c> of each executable: <c>vpk pack</c> checks that the main executable makes it.
/// </para>
/// </remarks>
public static class SuiteStartup
{
    /// <summary>The log of the hooks, in the install folder beside <c>current</c>: the hooks run before a tool sets up its own log.</summary>
    public const string HookLogFileName = "ShellIntegration.log";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Adds the command line, the taskbar identity of the tool and the install, update and uninstall hooks of the suite to the start-up code of
    /// Velopack.
    /// </summary>
    /// <remarks>
    /// A downloaded update is never applied at start-up: only the tool that downloaded it applies it, after the other tools agreed to close
    /// (<see cref="SuiteUpdater.CloseOtherToolsAsync"/>). A start of any tool would otherwise replace the files under the tools that still run.
    /// </remarks>
    /// <param name="app">The start-up code, from <see cref="VelopackApp.Build"/>.</param>
    /// <param name="tool">The executable that starts.</param>
    /// <param name="args">The command line of the process.</param>
    /// <returns>The start-up code, to run.</returns>
    public static VelopackApp Configure(VelopackApp app, SuiteApp tool, string[] args)
    {
        app = app
            .SetArgs(args)
            .SetAutoApplyOnStartup(false)
            .OnAfterInstallFastCallback(_ => RunHook("install", SuiteShellIntegration.Register))
            .OnAfterUpdateFastCallback(_ => RunHook("update", SuiteShellIntegration.Register))
            .OnBeforeUninstallFastCallback(_ => RunHook("uninstall", SuiteShellIntegration.Unregister));

        return tool.AppUserModelId is null ? app : app.SetAppUserModelId(tool.AppUserModelId);
    }

    private static void RunHook(string name, Action<string> hook)
    {
        string installFolder = AppContext.BaseDirectory;

        try
        {
            if (LogManager.Configuration is null)
            {
                string logFile = Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(installFolder)) ?? installFolder, HookLogFileName);

                LogManager.Setup().LoadConfiguration(builder => builder.ForLogger().FilterMinLevel(LogLevel.Info).WriteToFile(logFile));
            }

            // A portable copy has no uninstall, so nothing it registered would ever be removed.
            if (VelopackLocator.Current.IsPortable)
            {
                s_logger.Info("The {0} hook of a portable copy registers nothing.", name);

                return;
            }

            hook(installFolder);
        }
        catch (Exception exception)
        {
            // The hook never fails the install: Velopack would otherwise start the tool with its own switches.
            s_logger.Error(exception, "The {0} hook of the shell integration failed.", name);
        }
        finally
        {
            LogManager.Flush();
        }
    }
}

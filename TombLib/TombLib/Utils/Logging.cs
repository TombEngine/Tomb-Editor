#nullable enable

using NLog;
using NLog.Config;
using NLog.Targets;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TombLib.Utils
{
    public class Logging : IDisposable
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        /// <summary>How many logs of earlier starts are kept, so that a user who starts the program again after a crash still has the log of the crash.</summary>
        public const int DefaultArchiveCount = 3;

        private const string _layout =
            "[${date:format=HH\\:mm\\:ss.fff} ${pad:padding=5:inner=${level:uppercase=true}}] ${logger} | ${message} | " +
            "${exception:innerFormat=Type,Message,StackTrace:maxInnerExceptionLevel=32:" +
            "innerExceptionSeparator=\r\n\r\n\r\n:separator=\r\n:format=Type,Message,Data,StackTrace}";

        public void HandleException(Exception exception)
        {
            LogManager.GetCurrentClassLogger().Fatal(exception, "Unhandled exception");
            LogManager.Flush();
        }

        /// <summary>
        /// The count of old logs that a setting of an earlier version means. Those versions kept none by default and wrote the 0 into their file, so a 0 is no choice of the user.
        /// </summary>
        public static int ArchiveCountFromEarlierVersion(int count)
            => count == 0 ? DefaultArchiveCount : count;

        /// <param name="fileName">The name of the log file, or <see langword="null"/> for the usual log of the program (<see cref="LogFileName"/>). A run that is no start of the user takes a file of its own.</param>
        public Logging(LogLevel minLogLevel, bool writeToFile, int archiveFileCount, IEnumerable<LogEventInfo> initialEvents, string? fileName = null)
        {
            // Set culture
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

            // Get assembly information
            var entryAssembly = Assembly.GetEntryAssembly();
            var assemblyProductAttribute = entryAssembly?.GetCustomAttribute<AssemblyProductAttribute>();
            var assemblyVersionAttribute = entryAssembly?.GetCustomAttribute<AssemblyFileVersionAttribute>();

            // Setup logging targets
            var config = new LoggingConfiguration();
            AddTargetAndRule(config, minLogLevel, new ColoredConsoleTarget("Console") { Layout = _layout, DetectConsoleAvailable = true });
            AddTargetAndRule(config, minLogLevel, new DebuggerTarget("Debugger") { Layout = _layout });
            if (writeToFile)
                AddTargetAndRule(config, minLogLevel, new FileTarget("File")
                {
                    Layout = _layout,
                    FileName = fileName is null ? LogFileName : Path.Combine(Path.GetDirectoryName(LogFileName) ?? string.Empty, fileName),
                    KeepFileOpen = true,
                    DeleteOldFileOnStartup = true,

                    MaxArchiveFiles = archiveFileCount,
                    // One number per start. With a date in the name, the logs of one day can end up in one file.
                    ArchiveNumbering = ArchiveNumberingMode.Sequence,
                    ArchiveOldFileOnStartup = archiveFileCount > 0
                });
            LogManager.Configuration = config;

            // Setup application exception handler to use nlog
            AppDomain.CurrentDomain.UnhandledException += (sender, e) => HandleException(e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject.ToString()));

            // Give startup information about the application in the log
            logger.Info((assemblyProductAttribute?.Product ?? "TombLib") + " version " + (assemblyVersionAttribute?.Version ?? "?") + " is starting");
            logger.Info("Framework version: " + FrameworkVersion);
            logger.Info("TombLib Git Revision: " + GitVersion);

            // Raise initial exceptions
            if (initialEvents != null)
                foreach (var initialEvent in initialEvents)
                    logger.Log(initialEvent);
        }

        public void Dispose()
        {
            var assemblyProductAttribute = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyProductAttribute>();
            logger.Info((assemblyProductAttribute?.Product ?? "TombLib") + " has exited cleanly.");
        }

        private static Target AddTargetAndRule(LoggingConfiguration loggingConfiguration, LogLevel minLevel, Target target)
        {
            loggingConfiguration.AddTarget(target);
            loggingConfiguration.AddRule(minLevel, LogLevel.Fatal, target);
            return target;
        }

        public static string LogFileName
        {
            get
            {
                var assemblyProductAttribute = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyProductAttribute>();
                string fileName = assemblyProductAttribute?.Product ?? "TombLib";
                fileName = fileName.Replace(" ", "") + "Log.txt";
                // The log is user data: it lives in the folder of the tool below the user data of the suite, never in the install folder.
                return Path.Combine(SuiteUserData.GetToolFolder(SuiteUserData.GetToolOfEntryAssembly()), fileName);
            }
        }

        public static string GitVersion
        {
            get
            {
                using (Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("version"))
                {
                    if (stream == null)
                        return "<Information missing>";
                    using (StreamReader reader = new StreamReader(stream))
                        return reader.ReadToEnd();
                }
            }
        }

        public static string FrameworkVersion
        {
            get
            {
                var result = Assembly.GetExecutingAssembly()
                               .GetCustomAttributes(false).OfType<TargetFrameworkAttribute>()
                               .FirstOrDefault()?.FrameworkName ?? string.Empty;

                return result.Substring(result.LastIndexOf("=v") + 2);
            }
        }
    }
}

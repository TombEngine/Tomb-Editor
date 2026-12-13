#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TombIDE.Hosting;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.Shared;
using TombIDE.Shared.SharedClasses;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.Workbench.AgentBridge;

namespace TombIDE
{
	internal static class Program
	{
		/// <summary>
		/// The main entry point for the application.
		/// </summary>
		/// <returns>The exit code of the process.</returns>
		[STAThread]
		private static int Main(string[] args)
		{
			// An agent starts this executable with the relay flag and speaks MCP over its standard input and output; no window may be created and no
			// WPF or WinForms type may load first (plan section 7). The runtime loads the types that a method names when it compiles the method, so
			// the rest of the start-up is in a method of its own. Nothing before this check may touch the UI libraries.
			if (AgentBridgeRelay.IsRequested(args))
				return AgentBridgeRelay.Run();

			// A relaunch (Back to start, a restart after the paths of the project changed) starts the new process while the old one winds down: it waits
			// for the old one to exit before it opens anything, so the two never hold the same files, drafts or log at once.
			args = ApplicationRelaunch.WaitForPredecessor(args, TimeSpan.FromSeconds(30));

			int exitCode = Run(args, out ProcessStartInfo? relaunch);

			// Everything of this process is released here: the windows, the studio, the log. The new process waits for this one to exit as well.
			ApplicationRelaunch.Start(relaunch);

			return exitCode;
		}

		private static int Run(string[] args, out ProcessStartInfo? relaunch)
		{
			relaunch = null;

			// The log file is TombIDELog.txt next to the executable, as TombEditorLog.txt is for Tomb Editor (plan T42). It starts first, so
			// everything that follows, the composition included, can log.
			using var log = new Logging(LogLevel.Info, writeToFile: true, archiveFileCount: 0, initialEvents: []);

			// The theme is the one that the user chose in the studio, kept in TombIDEConfiguration.xml. The WinForms frame stays on the DarkUI colors of WinForms, so the picker shows its scope note.
			var ideConfiguration = IDEConfiguration.Load();

			// The suite theme and the user themes are shared below the user data of the suite; the first start copies those of an old install. The settings
			// of this IDE stay in its program folder (it is not shipped by the updater).
			SuiteDataMigration.EnsureMigrated(null);

			var themeOptions = new AppThemeOptions(
				ThemeSelectionStore.FromDelegates(() => ideConfiguration.ColorTheme, (id, _) => SaveColorTheme(ideConfiguration, id)),
				SuiteUserData.ThemesFolder)
			{
				ShellFollowsTheme = false,
				Suite = new SuiteThemeOptions(SuiteUserData.SuiteThemeFile, SuiteThemeOptions.TombIDE),
				TextRendering = TextRenderingStore.FromDelegates(
					() => TextRenderingStore.Parse(ideConfiguration.TextRendering),
					(choice, _) => SaveTextRendering(ideConfiguration, choice))
			};

			var services = WPFInitializer.InitializeWPF(themeOptions);
			services.AddStudioLogging();

			services.AddScriptingStudio();

			// ProjectMaster reaches the studio of the opened project through this relay (plan T27).
			services.AddStudioRequestRelay();

			ServiceProvider provider = services.BuildServiceProvider();
			var themes = provider.GetRequiredService<AppThemeService>();

			ServiceLocator.Configure(provider);

			try
			{
				return RunApplication(args, log, ideConfiguration, themes, out relaunch);
			}
			finally
			{
				// The services that hold something unwritten (the named layouts) flush it here, after the last window is gone.
				provider.DisposeAtExit();
				themes.Dispose();
			}
		}

		private static int RunApplication(string[] args, Logging log, IDEConfiguration ideConfiguration, AppThemeService themes, out ProcessStartInfo? relaunch)
		{
			relaunch = null;

			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

			UpdateNGCompilerPaths();

			Application.EnableVisualStyles();
			Application.SetDefaultFont(new System.Drawing.Font("Segoe UI", 8.25f));
			Application.SetCompatibleTextRenderingDefault(false);

			// WinForms shows its own dialog for an unhandled exception on the UI thread; log it first (NLog flushes on exit).
			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
			Application.ThreadException += (_, e) => OnThreadException(log, e.Exception);

			if (SynchronizationContext.Current is null)
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

			var availableProjects = XmlHandling.GetProjectsFromXml().ToList();

			using var ide = new IDE(ideConfiguration, availableProjects);

			IDE.Instance = ide;

			using var form = new FormStart(ide);

			// The folder of the user's themes is watched once the first window shows (not while it starts), so a theme file that is dropped there shows in the list.
			form.Shown += (_, _) => themes.StartWatching();

			if (args.Length > 0)
			{
				if (!Path.GetExtension(args[0]).Equals(".trproj", StringComparison.OrdinalIgnoreCase))
				{
					MessageBox.Show("Invalid file type. TombIDE can only open .trproj files.", "Error",
						MessageBoxButtons.OK, MessageBoxIcon.Error);

					return 1;
				}

				ide.IDEConfiguration.RememberedProject = string.Empty;
				form.OpenTrprojWithTombIDE(args[0]); // Changes ide.Configuration.RememberedProject to the opened project on success

				if (string.IsNullOrEmpty(ide.IDEConfiguration.RememberedProject))
					return 0; // Opening project failed

				Application.Run(form);

				// Reset the RememberedProject setting after closing
				ide.IDEConfiguration.RememberedProject = string.Empty;
				ide.IDEConfiguration.Save();
			}
			else
				Application.Run(form);

			relaunch = form.PendingRelaunch;

			return 0;
		}

		// The studio stores the choice of the theme in the configuration that the IDE keeps, so the IDE saves it with its other settings, and the configuration that it saves at exit holds it.
		private static ValueTask SaveColorTheme(IDEConfiguration configuration, string id)
		{
			configuration.ColorTheme = id;
			configuration.Save();

			return ValueTask.CompletedTask;
		}

		// The choice "Text rendering" lives in the same configuration as the theme.
		private static ValueTask SaveTextRendering(IDEConfiguration configuration, TextRenderingChoice choice)
		{
			configuration.TextRendering = choice.ToString();
			configuration.Save();

			return ValueTask.CompletedTask;
		}

		private static void OnThreadException(Logging log, Exception exception)
		{
			log.HandleException(exception);

			using var dialog = new ThreadExceptionDialog(exception);

			if (dialog.ShowDialog() == DialogResult.Abort)
				Environment.Exit(-1);
		}

		private static void UpdateNGCompilerPaths()
		{
			try
			{
				string programPath = DefaultPaths.ProgramDirectory;

				if (IsUnicodePath(programPath))
					throw new ArgumentException(
						"Your executing path contains non-ASCII symbols. This will not allow the compilers to work correctly.\n" +
						"Please consider removing all non-ASCII symbols from the executing path before launching TombIDE.");

				string virtualEnginePath = DefaultPaths.VGEDirectory;

				if (virtualEnginePath.Length > 255)
					throw new PathTooLongException(
						"Your executing path is too long. Please consider shortening your executing path " +
						"to a maximum of 244 symbols before launching TombIDE.");

				byte[] stringBytes = Encoding.ASCII.GetBytes(virtualEnginePath);

				byte[] bytesToWrite_01 = Enumerable.Repeat((byte)0x20, 2560).ToArray();
				// Make room for the VGE path in the bytesToWrite_01 array
				bytesToWrite_01 = bytesToWrite_01.Skip(stringBytes.Length).ToArray();
				// Merge the stringBytes array with the leftover items from the bytesToWrite_01 array, so the full array size is still 2560
				bytesToWrite_01 = stringBytes.Concat(bytesToWrite_01).ToArray();

				byte[] bytesToWrite_02 = Enumerable.Repeat((byte)0x20, 256).ToArray();
				// Make room for the VGE path in the bytesToWrite_02 array
				bytesToWrite_02 = bytesToWrite_02.Skip(stringBytes.Length).ToArray();
				// Merge the stringBytes array with the leftover items from the bytesToWrite_02 array, so the full array size is still 256
				bytesToWrite_02 = stringBytes.Concat(bytesToWrite_02).ToArray();

				string centerSettingsFilePath = Path.Combine(programPath, "TIDE", "NGC", "center_settings.bin");

				using FileStream stream = File.OpenWrite(centerSettingsFilePath);
				stream.Position = 4; // First game path offset
				stream.Write(bytesToWrite_01, 0, bytesToWrite_01.Length);

				stream.Position = 2820; // Second game path offset
				stream.Write(bytesToWrite_02, 0, bytesToWrite_02.Length);
			}
			catch (Exception ex)
			{
				MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
				Environment.Exit(-1);
			}
		}

		private static bool IsUnicodePath(string path) => path.Any(c => c > byte.MaxValue);
	}
}

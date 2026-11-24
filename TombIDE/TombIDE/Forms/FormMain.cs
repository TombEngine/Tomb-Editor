#nullable enable

using DarkUI.Forms;
using NLog;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using TombIDE.ProjectMaster;
using TombIDE.ProjectMaster.Services.TenApi;
using TombIDE.Hosting;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Shared;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.SharedClasses;
using TombIDE.Shared.SharedForms;
using TombLib.LevelData;
using TombLib.WPF.Services;

namespace TombIDE
{
	public partial class FormMain : DarkForm
	{
		// The width of the side bar buttons (48) plus its two border pixels, in pixels at 100 percent.
		private const int SideBarContentWidth = 50;

		private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

		private IDE _ide;
		private readonly IScriptingStudioHost _scriptingStudioHost;
		private readonly StudioRequestRelay? _requestRelay;
		private readonly AsyncCloseGate _closeGate;
		private readonly HostKeyMap _hostKeys;

		private bool _tenApiPending;

		private LevelManager levelManager;
		private PluginManager? pluginManager;
		private Miscellaneous miscellaneous;

		private WinEventDelegate eventDelegate;
		private IntPtr eventHook = IntPtr.Zero;

		/// <summary>
		/// Gets the .trproj file that TombIDE opens again after it closed with <see cref="DialogResult.Retry"/> (the paths of the project changed and
		/// TombIDE restarts), or <see langword="null"/>.
		/// </summary>
		public string? RelaunchProjectFilePath { get; private set; }

		#region Initialization

		public FormMain(IDE ide, IGameProject project, IScriptingStudioHostFactory scriptingStudioHostFactory)
		{
			InitializeComponent();
			Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

			_ide = ide;
			_ide.Project = project;
			_scriptingStudioHost = scriptingStudioHostFactory.Create(new GameProjectScriptingSource(ide));
			_closeGate = new AsyncCloseGate(this, TryRequestCloseAsync, StopScriptingStudioAsync, () => _scriptingStudioHost.HasUnsavedWork);
			_hostKeys = new HostKeyMap(OpenProjectFolder, LaunchGame);

			// ProjectMaster makes its script requests through the relay (plan T27); it reaches this studio from now until the studio stops.
			_requestRelay = ServiceLocator.GetService<StudioRequestRelay>();
			_requestRelay?.Attach(_scriptingStudioHost.Requests);

			_ide.IDEEventRaised += OnIDEEventRaised;
			_scriptingStudioHost.ExitRequested += (_, _) => Close();
			_scriptingStudioHost.ExternalContentChanged += (_, _) => _ide.ScriptEditor_IndicateExternalChange();

			levelManager = new LevelManager { Dock = DockStyle.Fill };
			tabPage_LevelManager.Controls.Add(levelManager);

			miscellaneous = new Miscellaneous { Dock = DockStyle.Fill };
			tabPage_Misc.Controls.Add(miscellaneous);

			if (_ide.Project.GameVersion == TRVersion.Game.TRNG)
			{
				pluginManager = new PluginManager { Dock = DockStyle.Fill };
				tabPage_Plugins.Controls.Add(pluginManager);
			}

			// A Tomb Engine project that was created before the API stubs were generated at install has none, and the studio never generates them (plan T32, T45); the language
			// server reads them when it starts, so they exist before the studio mounts. Generating them takes a moment (an XML parse and about 30 file writes), so it runs on a pool
			// thread behind the loading cover and the studio mounts after it; a project that has its stubs mounts at once (only the cheap copy of the .luarc can be left to do).
			_tenApiPending = TenApiProvisioningService.IsApiMissing(project);

			if (!_tenApiPending)
			{
				EnsureTenApi(project);
				MountScriptingStudio();
			}

			sideBar.Layout += (_, _) => BeginInvoke(FitSideBarWidth);

			Text = "TombIDE - " + _ide.Project.Name;

			eventDelegate = new WinEventDelegate(WinEventProc);
			eventHook = NativeMethods.SetWinEventHook(
				NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
				IntPtr.Zero, eventDelegate, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);

			panel_CoverLoading.BringToFront();
		}

		private void LaunchGame()
		{
			s_logger.Info("Launching the game from the key F4.");

			sideBar.LaunchGame();
		}

		private void OpenProjectFolder()
		{
			s_logger.Info("Showing the project folder in the file explorer: {0}", _ide.Project.DirectoryPath);

			SharedMethods.OpenInExplorer(_ide.Project.DirectoryPath);
		}

		private void MountScriptingStudio()
			=> _scriptingStudioHost.Mount(tabPage_ScriptingStudio, this);

		private static async Task EnsureTenApiAsync(IGameProject project)
		{
			try
			{
				TenApiProvisioningResult written = await TenApiProvisioningService.EnsureApiAsync(project);

				if (written != TenApiProvisioningResult.None)
					s_logger.Info("Generated the missing TEN API files of the project ({0}).", written);
			}
			catch (Exception ex)
			{
				// The project opens without the API completion; nothing else depends on the files.
				s_logger.Warn(ex, "The TEN API files of the project could not be generated.");
			}
		}

		private static void EnsureTenApi(IGameProject project)
		{
			try
			{
				TenApiProvisioningResult written = TenApiProvisioningService.EnsureApi(project);

				if (written != TenApiProvisioningResult.None)
					s_logger.Info("Generated the missing TEN API files of the project ({0}).", written);
			}
			catch (Exception ex)
			{
				// The project opens without the API completion; nothing else depends on the files.
				s_logger.Warn(ex, "The TEN API files of the project could not be generated.");
			}
		}

		public void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
		{
			if (!IsDisposed && NativeMethods.GetForegroundWindow() == Handle)
				_scriptingStudioHost.NotifyMainWindowFocusChanged(true);

			if (!IsDisposed && NativeMethods.GetForegroundWindow() != Handle)
				_scriptingStudioHost.NotifyMainWindowFocusChanged(false);

			if (IsDisposed)
				NativeMethods.UnhookWinEvent(eventHook);
		}

		/// <summary>
		/// Keeps the side bar as wide as its buttons, plus the scroll bar while the window is too short for all of them.
		/// </summary>
		/// <remarks>
		/// The side bar scrolls when the window is shorter than its buttons, which happens sooner on a monitor with a larger
		/// scaling factor. The scroll bar takes its width from the client area, so without this the buttons are cut off.
		/// </remarks>
		private void FitSideBarWidth()
		{
			if (IsDisposed || !sideBar.IsHandleCreated)
				return;

			int width = LogicalToDeviceUnits(SideBarContentWidth);

			if (sideBar.VerticalScroll.Visible)
				width += SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi);

			if (sideBar.Width != width)
				sideBar.Width = width;
		}

		protected override void OnLoad(EventArgs e)
		{
			ApplySavedSettings();

			base.OnLoad(e);
		}

		protected override async void OnShown(EventArgs e)
		{
			base.OnShown(e);

			// An exception that leaves an async void method is raised on the context of the form, where it ends the process; the start of the window ends here, whatever happens.
			try
			{
				// The window can close while the TEN API files are generated: the studio is then stopped and is not mounted afterwards (phase 10 part A review 4).
				bool goOn = await DeferredStudioMount.RunAsync(_tenApiPending, () => EnsureTenApiAsync(_ide.Project), MountScriptingStudio, () => IsDisposed || _closeGate.IsClosing);

				_tenApiPending = false;

				if (goOn)
					ShowLoadingAndInitialize();
			}
			catch (Exception ex)
			{
				s_logger.Error(ex, "The start of the main window failed.");
			}
		}

		private void ShowLoadingAndInitialize()
		{
			using var form = new FormLoading(_ide);

			if (form.ShowDialog(this) == DialogResult.OK)
			{
				// Initialize the IDE interfaces
				sideBar.Initialize(_ide);
				levelManager.Initialize(_ide);
				miscellaneous.Initialize(_ide);

				if (_ide.Project.GameVersion == TRVersion.Game.TRNG)
					pluginManager?.Initialize(_ide);

				sideBar.SelectedIDETabChanged += SideBar_SelectedIDETabChanged;
				sideBar.SelectIDETab(IDETab.LevelManager);

				// Drop the panel
				panel_CoverLoading.Dispose();
			}
		}

		// Keys that a WinForms control received: key preview raises KeyDown on the form. F3 is Find Next in every editor (owner rule of 2026-11-23: the standard key wins), so the
		// project folder is revealed with Shift+Alt+R, the key of VS Code for "reveal in the file explorer" (HostKeyMap).
		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);

			_ = _hostKeys.TryRun(e.KeyData);
		}

		// Keys typed in the WPF tree of a host (the Scripting Studio): WinForms raises no KeyDown on the form for them, but the key reaches here when WPF leaves it unhandled. Only F4 is
		// proven to arrive this way in the real executable; a key with Alt does not, which is why the studio binds Shift+Alt+R itself (HostKeyMap).
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (_hostKeys.TryRunFromHost(Control.FromChildHandle(msg.HWnd), keyData))
				return true;

			return base.ProcessCmdKey(ref msg, keyData);
		}

		protected override void OnClosing(CancelEventArgs e)
		{
			// The close prompt of the studio is asynchronous (plan T40), so the gate cancels the first close and closes the form again, with the
			// result of the first close, once the studio agreed and stopped.
			if (!_closeGate.Intercept(e))
				return;

			_ide.Project.Save();
			SaveSettings();

			base.OnClosing(e);
		}

		/// <summary>
		/// Stops the studio after it agreed to close.
		/// </summary>
		private async Task StopScriptingStudioAsync()
		{
			_requestRelay?.Attach(null);

			try
			{
				await _scriptingStudioHost.StopAsync();
			}
			catch (Exception ex)
			{
				// The process is closing anyway; a studio that stops badly must not keep TombIDE open.
				s_logger.Error(ex, "The Scripting Studio did not stop cleanly.");
			}
		}

		/// <summary>
		/// Asks the studio whether TombIDE can close. A prompt that fails counts as a refusal, so unsaved work is never lost to an error.
		/// </summary>
		private async Task<bool> TryRequestCloseAsync()
		{
			try
			{
				return await _scriptingStudioHost.RequestCloseAsync();
			}
			catch (Exception ex)
			{
				s_logger.Error(ex, "The Scripting Studio could not answer the close request.");

				DarkMessageBox.Show(this, "The Scripting Studio could not check for unsaved changes:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

				return false;
			}
		}

		private void ApplySavedSettings()
		{
			Size = _ide.IDEConfiguration.IDE_WindowSize;

			if (_ide.IDEConfiguration.IDE_OpenMaximized)
				WindowState = FormWindowState.Maximized;
		}

		private void SaveSettings()
		{
			_ide.IDEConfiguration.IDE_OpenMaximized = WindowState == FormWindowState.Maximized;

			if (WindowState == FormWindowState.Normal)
				_ide.IDEConfiguration.IDE_WindowSize = Size;
			else
				_ide.IDEConfiguration.IDE_WindowSize = RestoreBounds.Size;

			_ide.IDEConfiguration.Save();
		}

		#endregion Initialization

		#region IDE events

		private async void OnIDEEventRaised(IIDEEvent obj)
		{
			if (obj is IDE.ProjectScriptPathChangedEvent or IDE.ProjectLevelsPathChangedEvent)
				await OnProjectPathsChangedAsync(obj);
		}

		#endregion IDE events

		#region IDE event methods

		private async Task OnProjectPathsChangedAsync(IIDEEvent obj)
		{
			DialogResult result = DarkMessageBox.Show(this,
				"To apply the changes, you must restart TombIDE.\n" +
				"Are you sure you want to do that?",
				"Are you sure?", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

			if (result == DialogResult.Yes)
			{
				if (!await _closeGate.ConfirmAsync())
				{
					// User pressed "Cancel"

					DarkMessageBox.Show(this,
						"Operation canceled.\n" +
						"No paths have been affected.",
						"Operation canceled", MessageBoxButtons.OK, MessageBoxIcon.Information);

					return;
				}

				// The studio stops with the paths it worked with: it saves its session and drafts, and awaits the drafts it deletes. A restart that only
				// ended the application would skip all of that (Application.Exit ends a modal dialog without closing the form).
				await _closeGate.StopAsync();

				try
				{
					ApplyChangedPaths(obj);
				}
				catch (Exception ex)
				{
					s_logger.Error(ex, "The changed project paths could not be applied.");

					DarkMessageBox.Show(this, "The changed paths could not be applied:\n" + ex.Message + "\n\nTombIDE will close.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

					_closeGate.Finish(DialogResult.Cancel);

					return;
				}

				// The new process starts after this one ended (see ApplicationRelaunch), once the form closed and the application unwound.
				RelaunchProjectFilePath = _ide.Project.GetTrprojFilePath();
				_closeGate.Finish(DialogResult.Retry);
			}
			else if (result == DialogResult.No)
			{
				DarkMessageBox.Show(this,
					"Operation canceled.\n" +
					"No paths have been affected.",
					"Operation canceled", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
		}

		private void ApplyChangedPaths(IIDEEvent obj)
		{
			if (obj is IDE.ProjectScriptPathChangedEvent spce)
			{
				_ide.Project.SetScriptRootDirectory(spce.NewPath);
			}
			else if (obj is IDE.ProjectLevelsPathChangedEvent lpce)
			{
				_ide.Project.KnownLevelProjectFilePaths.Clear();
				_ide.Project.LevelsDirectoryPath = lpce.NewPath;
			}
		}

		#endregion IDE event methods

		#region Other events

		private void SideBar_SelectedIDETabChanged(object? sender, IDETab e) => SelectIDETab(e);

		private void SelectIDETab(IDETab tab)
		{
			_scriptingStudioHost.NotifyHostTabActivated();

			switch (tab)
			{
				case IDETab.LevelManager:
					tablessTabControl.SelectTab(0);
					break;

				case IDETab.ScriptingStudio:
					tablessTabControl.SelectTab(1);
					break;

				case IDETab.PluginManager:
					if (_ide.Project.GameVersion == TRVersion.Game.TRNG)
						tablessTabControl.SelectTab(2);
					else if (_ide.Project.GameVersion == TRVersion.Game.TombEngine)
						VSCodeUtils.OpenDirectoryInVSCode(this, _ide.IDEConfiguration, _ide.Project.GetScriptRootDirectory());

					break;

				case IDETab.Miscellaneous:
					tablessTabControl.SelectTab(3);
					break;
			}
		}

		#endregion Other events
	}
}

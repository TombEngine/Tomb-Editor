#nullable enable

using DarkUI.Forms;
using NLog;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using TombIDE.ProjectMaster;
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
		private bool _scriptingStudioShutdownStarted;
		private bool _scriptingStudioShutdownCompleted;

		private LevelManager levelManager;
		private PluginManager? pluginManager;
		private Miscellaneous miscellaneous;

		private WinEventDelegate eventDelegate;
		private IntPtr eventHook = IntPtr.Zero;

		#region Initialization

		public FormMain(IDE ide, IGameProject project, IScriptingStudioHostFactory scriptingStudioHostFactory)
		{
			InitializeComponent();
			Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

			_ide = ide;
			_ide.Project = project;
			_scriptingStudioHost = scriptingStudioHostFactory.Create(new GameProjectScriptingSource(ide));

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

			_scriptingStudioHost.Mount(tabPage_ScriptingStudio, this);

			sideBar.Layout += (_, _) => BeginInvoke(FitSideBarWidth);

			Text = "TombIDE - " + _ide.Project.Name;

			eventDelegate = new WinEventDelegate(WinEventProc);
			eventHook = NativeMethods.SetWinEventHook(
				NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
				IntPtr.Zero, eventDelegate, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);

			panel_CoverLoading.BringToFront();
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

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);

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

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);

			if (ModifierKeys == Keys.None)
			{
				if (e.KeyCode == Keys.F3)
					SharedMethods.OpenInExplorer(_ide.Project.DirectoryPath);

				if (e.KeyCode == Keys.F4)
					sideBar.LaunchGame();
			}
		}

		protected override async void OnClosing(CancelEventArgs e)
		{
			if (_scriptingStudioShutdownCompleted)
			{
				_ide.Project.Save();
				SaveSettings();
				base.OnClosing(e);
				return;
			}

			// The close prompt of the studio is asynchronous (plan T40). The first close is always cancelled; the prompt is awaited without a
			// nested message pump, and when the user agreed the form closes again, which takes the branch above.
			e.Cancel = true;

			if (_scriptingStudioShutdownStarted)
				return;

			_scriptingStudioShutdownStarted = true;

			if (!await TryStopScriptingStudioAsync())
			{
				_scriptingStudioShutdownStarted = false;
				return;
			}

			_scriptingStudioShutdownCompleted = true;

			// The awaits above can all complete synchronously, which leaves this code inside the first close; closing from in there would be undone
			// by its cancellation. The form closes once the first close has returned.
			BeginInvoke(new Action(Close));
		}

		/// <summary>
		/// Asks the studio whether TombIDE can close, and stops it when the user agreed.
		/// </summary>
		/// <returns><see langword="true"/> when the studio stopped and TombIDE can close; <see langword="false"/> when the user cancelled or the prompt failed.</returns>
		private async Task<bool> TryStopScriptingStudioAsync()
		{
			if (!await TryRequestCloseAsync())
				return false;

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

			return true;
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
			else if (obj is IDE.RequestProgramCloseEvent)
				Close();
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
				if (!await TryRequestCloseAsync())
				{
					// User pressed "Cancel"

					DarkMessageBox.Show(this,
						"Operation canceled.\n" +
						"No paths have been affected.",
						"Operation canceled", MessageBoxButtons.OK, MessageBoxIcon.Information);

					return;
				}

				if (obj is IDE.ProjectScriptPathChangedEvent spce)
					_ide.Project.SetScriptRootDirectory(spce.NewPath);
				else if (obj is IDE.ProjectLevelsPathChangedEvent lpce)
				{
					_ide.Project.KnownLevelProjectFilePaths.Clear();
					_ide.Project.LevelsDirectoryPath = lpce.NewPath;
				}

				RestartApplication();
			}
			else if (result == DialogResult.No)
			{
				DarkMessageBox.Show(this,
					"Operation canceled.\n" +
					"No paths have been affected.",
					"Operation canceled", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

		/// <summary>
		/// WARNING: This method doesn't ask the Scripting Studio for closing permissions !!!
		/// </summary>
		private void RestartApplication()
		{
			_ide.Project.Save();
			SaveSettings();

			Application.Exit();

			// Restart with the current project selected
			var startInfo = new ProcessStartInfo
			{
				FileName = Assembly.GetExecutingAssembly().Location,
				Arguments = "\"" + _ide.Project.GetTrprojFilePath() + "\"",
				WorkingDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
				UseShellExecute = true
			};

			Process.Start(startInfo);
		}

		#endregion Other events
	}
}

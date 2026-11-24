using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Interop;
using TombIDE.Hosting;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench.Panes;
using WpfListBox = System.Windows.Controls.ListBox;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The host keys of the main window (Shift+Alt+R reveals the project folder, F4 launches the game) reach their action when the focus is in the WPF tree of the Scripting Studio
/// (phase 8 review, finding 9). WinForms raises no <c>KeyDown</c> on a form for a key that a WPF window received, so the form takes the key from <c>ProcessCmdKey</c>, which the
/// <see cref="ElementHost"/> reaches after WPF left the key unhandled; the tests deliver the keys the way the message loop does (the pre-processing of the focused window), with the
/// modifier keys of the thread faked.
/// </summary>
[TestClass]
public class HostKeyRoutingTests
{
	private const int WmKeyDown = 0x0100;
	private const int WmKeyUp = 0x0101;
	private const int WmSysKeyDown = 0x0104;
	private const int VkShift = 0x10;
	private const int VkMenu = 0x12;

	// The lParam of a key press carries its scan code, which the key bindings of the studio read the position of the key from (0x3E is F4).
	private static readonly IntPtr F4LParam = (IntPtr)((0x3E << 16) | 1);

	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

	[DllImport("user32.dll")]
	private static extern bool GetKeyboardState(byte[] keyState);

	[DllImport("user32.dll")]
	private static extern bool SetKeyboardState(byte[] keyState);

	[TestMethod]
	[DataRow(Keys.Shift | Keys.Alt | Keys.R, "folder")]
	[DataRow(Keys.Shift | Keys.Alt, null)]
	[DataRow(Keys.F4, "game")]
	[DataRow(Keys.Alt | Keys.F4, null)]
	[DataRow(Keys.R, null)]
	public void TheMapRunsTheActionOfAHostKey_AndNothingForAnyOtherKey(Keys keyData, string? expected)
	{
		var calls = new List<string>();
		var map = new HostKeyMap(() => calls.Add("folder"), () => calls.Add("game"));

		Assert.AreEqual(expected is not null, map.TryRun(keyData));
		CollectionAssert.AreEqual(expected is null ? Array.Empty<string>() : new[] { expected }, calls);
	}

	[TestMethod]
	public void TheDecisionOfTheMainForm_ServesAHostOnly_AWinFormsControlAndNoTargetKeepTheOldPath() => WpfTestHost.Run(() =>
	{
		var calls = new List<string>();
		var map = new HostKeyMap(() => calls.Add("folder"), () => calls.Add("game"));

		using var host = new ElementHost();
		using var box = new System.Windows.Forms.TextBox();

		// This is the decision that FormMain.ProcessCmdKey makes, called by the form itself.
		Assert.IsTrue(map.TryRunFromHost(host, Keys.F4), "A key for a WPF host is handled.");
		Assert.IsFalse(map.TryRunFromHost(box, Keys.F4), "A WinForms control gets its key through OnKeyDown, so ProcessCmdKey leaves it alone.");
		Assert.IsFalse(map.TryRunFromHost(null, Keys.F4), "A message that belongs to no control is left alone.");
		Assert.IsFalse(map.TryRunFromHost(host, Keys.Alt | Keys.F4), "Alt+F4 stays the close key.");
		CollectionAssert.AreEqual(new[] { "game" }, calls);
	});

	[TestMethod]
	public void AKeyTypedInTheWpfTreeOfAHost_ReachesTheFormThroughProcessCmdKey_AndRaisesNoKeyDownThere() => WpfTestHost.Run(() =>
	{
		using var form = new KeyForm();

		byte[] saved = FakeModifiers(shift: true, alt: true);

		try
		{
			// The pre-processing of the message loop runs on the control that owns the focused window, which is the host for a WPF window.
			var message = Message.Create(form.Source.Handle, WmSysKeyDown, (IntPtr)'R', (IntPtr)(1 << 29));
			bool handled = form.Host.PreProcessMessage(ref message);

			Assert.IsTrue(handled, "The host key is handled.");
			CollectionAssert.AreEqual(new[] { "folder" }, form.Calls);
			CollectionAssert.AreEqual(new[] { "ProcessCmdKey:" + (Keys.Shift | Keys.Alt | Keys.R) }, form.Trace, "The key arrived through ProcessCmdKey, and no KeyDown was raised on the form.");
		}
		finally
		{
			SetKeyboardState(saved);
		}
	});

	[TestMethod]
	public void F4InTheWpfTreeOfAHost_LaunchesTheGame_AndAKeyThatIsNoHostKeyContinuesToTheEditor() => WpfTestHost.Run(() =>
	{
		using var form = new KeyForm();

		var f4 = Message.Create(form.Source.Handle, WmKeyDown, (IntPtr)(int)Keys.F4, IntPtr.Zero);

		Assert.IsTrue(form.Host.PreProcessMessage(ref f4));
		CollectionAssert.AreEqual(new[] { "game" }, form.Calls);

		var letter = Message.Create(form.Source.Handle, WmKeyDown, (IntPtr)'A', IntPtr.Zero);

		Assert.IsFalse(form.Host.PreProcessMessage(ref letter), "WPF and the form leave an ordinary key to the editor.");
		CollectionAssert.AreEqual(new[] { "game" }, form.Calls);
	});

	[TestMethod]
	public void F4WithTheFocusInTheResultList_IsTheStudiosOnlyWhileThereAreResults_AndTheHostsOtherwise() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(show: false);

		// The real route: the workbench is the child of the host, the key goes through the pre-processing of the message loop, the router of the studio, and then ProcessCmdKey of the form.
		using var form = new KeyForm(studio.View);

		studio.View.Dock.Presenter.ShowPanel(StudioPaneIds.FindInFiles);

		// The pane is a tab behind Problems: its content has no visual tree until the tab is selected.
		studio.View.Dock.Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(static anchorable => anchorable.ContentId == StudioPaneIds.FindInFiles).IsSelected = true;
		WpfTestHost.Flush();

		WpfListBox list = FindList(studio.View);

		Assert.IsTrue(list.Focus());
		WpfTestHost.Flush();
		Assert.IsTrue(list.IsKeyboardFocusWithin, "The focus is in the list of the Find in Files pane.");

		// No result: the empty list does not take the key, so it goes on to the form and launches the game.
		Assert.IsTrue(PressF4(form));
		CollectionAssert.AreEqual(new[] { "game" }, form.Calls);

		var search = studio.Services.GetRequiredService<FindInFilesViewModel>();

		search.FindText = "Language";

		await search.FindAsync();
		WpfTestHost.Flush();

		Assert.IsTrue(list.Focus());

		// With a result the studio walks it, and the game is not launched.
		Assert.IsTrue(PressF4(form));
		CollectionAssert.AreEqual(new[] { "game" }, form.Calls, "The key was the studio's.");
		Assert.IsNotNull(search.Results.SelectedRow, "The first result is selected.");

		search.ClearResultsCommand.Execute(null);
		WpfTestHost.Flush();
		Assert.IsTrue(list.Focus());

		Assert.IsTrue(PressF4(form));
		CollectionAssert.AreEqual(new[] { "game", "game" }, form.Calls, "A cleared list gives the key back to the host.");
	});

	[TestMethod]
	public void WithoutTheProcessCmdKeyRoute_TheKeyOfAWpfWindowNeverReachesKeyDown_WhichIsWhyTheOldHandlerOfTheFormSawNothing() => WpfTestHost.Run(() =>
	{
		// The handler of the form before the fix: only OnKeyDown, key preview on.
		using var form = new KeyForm(routeProcessCmdKey: false);

		byte[] saved = FakeModifiers(shift: true, alt: true);

		try
		{
			var message = Message.Create(form.Source.Handle, WmSysKeyDown, (IntPtr)'R', (IntPtr)(1 << 29));

			_ = form.Host.PreProcessMessage(ref message);

			CollectionAssert.AreEqual(Array.Empty<string>(), form.Calls, "The old handler never ran.");
			CollectionAssert.DoesNotContain(form.Trace, "OnKeyDown:" + (Keys.Shift | Keys.Alt | Keys.R), "WinForms raised no KeyDown on the form for a key of the WPF window.");
		}
		finally
		{
			SetKeyboardState(saved);
		}
	});

	private static WpfListBox FindList(DependencyObject root)
		=> FindListOrNull(root) ?? throw new InvalidOperationException("The result list was not found.");

	private static WpfListBox? FindListOrNull(DependencyObject root)
	{
		if (root is WpfListBox list && list.Name == "List" && IsInResultList(list))
			return list;

		for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
		{
			if (FindListOrNull(System.Windows.Media.VisualTreeHelper.GetChild(root, i)) is { } found)
				return found;
		}

		return null;
	}

	private static bool IsInResultList(DependencyObject element)
	{
		for (DependencyObject? node = element; node is not null; node = System.Windows.Media.VisualTreeHelper.GetParent(node))
		{
			if (node is TombIDE.ScriptingStudio.Features.Results.ResultListView)
				return true;
		}

		return false;
	}

	// A press and a release: a second press with no release in between is an auto-repeat to WPF, which the key bindings ignore.
	private static bool PressF4(KeyForm form)
	{
		var down = Message.Create(form.Source.Handle, WmKeyDown, (IntPtr)(int)Keys.F4, F4LParam);
		bool handled = form.Host.PreProcessMessage(ref down);

		// The release goes to the window of WPF, as the message loop delivers it (the host only pre-processes a press).
		_ = SendMessage(form.Source.Handle, WmKeyUp, (IntPtr)(int)Keys.F4, unchecked((IntPtr)(int)0xC03E0001));

		return handled;
	}

	private static byte[] FakeModifiers(bool shift, bool alt)
	{
		byte[] state = new byte[256];

		_ = GetKeyboardState(state);

		byte[] saved = (byte[])state.Clone();

		if (shift)
			state[VkShift] = 0x80;

		if (alt)
			state[VkMenu] = 0x80;

		_ = SetKeyboardState(state);

		return saved;
	}

	// The two overrides of the main form, over a host with a WPF text box, and a trace of what the form saw.
	private sealed class KeyForm : Form
	{
		private readonly HostKeyMap _keys;
		private readonly bool _routeProcessCmdKey;

		public KeyForm(bool routeProcessCmdKey = true)
			: this(new WpfTextBox(), routeProcessCmdKey)
		{
		}

		public KeyForm(UIElement child, bool routeProcessCmdKey = true)
		{
			_routeProcessCmdKey = routeProcessCmdKey;
			KeyPreview = true;
			Calls = [];
			Trace = [];
			_keys = new HostKeyMap(() => Calls.Add("folder"), () => Calls.Add("game"));

			Host = new ElementHost { Dock = DockStyle.Fill, Child = child };
			Controls.Add(Host);

			ShowInTaskbar = false;
			StartPosition = FormStartPosition.Manual;
			Location = new System.Drawing.Point(-3000, -3000);
			Show();

			Source = (HwndSource)PresentationSource.FromVisual(Host.Child)!;
		}

		public ElementHost Host { get; }

		public HwndSource Source { get; }

		public List<string> Calls { get; }

		public List<string> Trace { get; }

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);

			Trace.Add("OnKeyDown:" + e.KeyData);
			_ = _keys.TryRun(e.KeyData);
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			Trace.Add("ProcessCmdKey:" + keyData);

			if (_routeProcessCmdKey && _keys.TryRunFromHost(Control.FromChildHandle(msg.HWnd), keyData))
				return true;

			return base.ProcessCmdKey(ref msg, keyData);
		}
	}
}

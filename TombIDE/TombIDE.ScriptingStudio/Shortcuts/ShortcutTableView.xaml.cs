using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// The shortcut table (F47): the commands with their keys, the box that records the keys, and the buttons that assign, remove and reset them. Its data context is a
/// <see cref="ShortcutTableViewModel"/>.
/// </summary>
public sealed partial class ShortcutTableView : UserControl
{
	private readonly KeyChordRecorder _recorder = new();

	/// <summary>
	/// Initializes a new instance of the <see cref="ShortcutTableView"/> class.
	/// </summary>
	public ShortcutTableView()
	{
		InitializeComponent();

		// The box reads the keys itself: a shortcut that it records must not run while the user is choosing it.
		Recorder.PreviewKeyDown += HandleRecorderKeyDown;
		Recorder.GotKeyboardFocus += (_, _) => _recorder.Reset();
	}

	private void HandleRecorderKeyDown(object sender, KeyEventArgs e)
	{
		if (DataContext is not ShortcutTableViewModel model)
			return;

		KeyChordRecordOutcome outcome = _recorder.Record(e);

		if (outcome == KeyChordRecordOutcome.PassedOn)
			return;

		if (outcome == KeyChordRecordOutcome.Canceled)
			model.Record(default);
		else if (outcome == KeyChordRecordOutcome.Recorded)
			model.Record(_recorder.Draft);

		e.Handled = true;
	}
}

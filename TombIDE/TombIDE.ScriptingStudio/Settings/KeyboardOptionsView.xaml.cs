using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page of keyboard shortcuts of the Options window: the list of the commands, the box that records the keys, and the buttons that assign, remove and reset them.
/// </summary>
internal sealed partial class KeyboardOptionsView : UserControl
{
	private readonly KeyboardPageViewModel _model;
	private readonly KeyChordRecorder _recorder = new();

	/// <summary>
	/// Initializes a new instance of the <see cref="KeyboardOptionsView"/> class.
	/// </summary>
	/// <param name="model">The model of the page.</param>
	public KeyboardOptionsView(KeyboardPageViewModel model)
	{
		InitializeComponent();

		_model = model;
		DataContext = model;

		// The box reads the keys itself: a shortcut of the studio that it records must not run while the user is choosing it.
		Recorder.PreviewKeyDown += HandleRecorderKeyDown;
		Recorder.GotKeyboardFocus += (_, _) => _recorder.Reset();
	}

	private void HandleRecorderKeyDown(object sender, KeyEventArgs e)
	{
		KeyChordRecordOutcome outcome = _recorder.Record(e);

		if (outcome == KeyChordRecordOutcome.PassedOn)
			return;

		if (outcome == KeyChordRecordOutcome.Canceled)
			_model.Record(default);
		else if (outcome == KeyChordRecordOutcome.Recorded)
			_model.Record(_recorder.Draft);

		e.Handled = true;
	}

	private void HandleAssign(object sender, RoutedEventArgs e)
		=> _ = _model.Assign(takeOver: false);

	private void HandleTakeOver(object sender, RoutedEventArgs e)
		=> _ = _model.Assign(takeOver: true);

	private void HandleRemove(object sender, RoutedEventArgs e)
		=> _model.Remove();

	private void HandleReset(object sender, RoutedEventArgs e)
		=> _model.Reset();

	private void HandleResetAll(object sender, RoutedEventArgs e)
		=> _model.ResetAll();

	private void HandleClassic(object sender, RoutedEventArgs e)
		=> _model.UseClassicPreset();
}

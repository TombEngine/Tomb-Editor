using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Documents.ViewSwitch;

/// <summary>
/// The button that takes the user from a file to its other view: "View Code" in a designer and "View Designer" in the text editor. A designer shows it in its own chrome (the footer of
/// the section list of the string table), the text editor of a file that has a designer shows it in a strip above the text (<see cref="EditorViewSwitchHost"/>); the glyph, the
/// label, the tip and the accessible name come from here, so every place reads the same.
/// </summary>
internal sealed partial class ViewSwitchButton : UserControl
{
	/// <summary>
	/// Identifies the <see cref="Command"/> property.
	/// </summary>
	public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
		nameof(Command),
		typeof(ICommand),
		typeof(ViewSwitchButton));

	/// <summary>
	/// Identifies the <see cref="Kind"/> property.
	/// </summary>
	public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
		nameof(Kind),
		typeof(EditorViewKind),
		typeof(ViewSwitchButton),
		new PropertyMetadata(EditorViewKind.Code, static (d, _) => ((ViewSwitchButton)d).ShowKind()));

	/// <summary>
	/// Identifies the <see cref="IsFlat"/> property.
	/// </summary>
	public static readonly DependencyProperty IsFlatProperty = DependencyProperty.Register(
		nameof(IsFlat),
		typeof(bool),
		typeof(ViewSwitchButton),
		new PropertyMetadata(true, static (d, _) => ((ViewSwitchButton)d).ShowStyle()));

	/// <summary>
	/// Initializes a new instance of the <see cref="ViewSwitchButton"/> class.
	/// </summary>
	public ViewSwitchButton()
	{
		InitializeComponent();

		ShowKind();
		ShowStyle();
	}

	/// <summary>
	/// Gets or sets the command that opens the other view of the file.
	/// </summary>
	public ICommand? Command
	{
		get => (ICommand?)GetValue(CommandProperty);
		set => SetValue(CommandProperty, value);
	}

	/// <summary>
	/// Gets or sets the view that the button leads to.
	/// </summary>
	public EditorViewKind Kind
	{
		get => (EditorViewKind)GetValue(KindProperty);
		set => SetValue(KindProperty, value);
	}

	/// <summary>
	/// Gets or sets a value indicating whether the button has no frame (a strip above the text) or the frame of a DarkUI button (a footer).
	/// </summary>
	public bool IsFlat
	{
		get => (bool)GetValue(IsFlatProperty);
		set => SetValue(IsFlatProperty, value);
	}

	private void ShowKind()
	{
		bool isCode = Kind == EditorViewKind.Code;

		Glyph.Icon = isCode ? "Misc/ide-script" : "General/Multiline-text";

		var label = Localized(isCode ? "TombIDE.Commands.view.code" : "TombIDE.Commands.view.designer");

		_ = Label.SetBinding(TextBlock.TextProperty, label);
		_ = Switch.SetBinding(AutomationProperties.NameProperty, label);
		_ = Switch.SetBinding(ToolTipProperty, Localized(isCode ? "TombIDE.ViewSwitch.CodeTip" : "TombIDE.ViewSwitch.DesignerTip"));
	}

	// The frameless button of the studio toolbars, or the implicit button of DarkUI.
	private void ShowStyle()
		=> Switch.SetResourceReference(StyleProperty, IsFlat ? "ButtonFlat" : typeof(Button));

	private static Binding Localized(string key)
		=> new($"[{key}]") { Mode = BindingMode.OneWay, Source = Localizer.Instance };
}

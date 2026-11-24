using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The header of a group of results in one look for every list of the studio: a chevron, the icon of the file, its name, its folder in the muted colour and the number
/// of results in a badge. Problems, Find in Files and References use it.
/// </summary>
/// <remarks>
/// The control is a toggle: it is checked while the group shows its rows. The template is in <c>ResultStyles.xaml</c>, which the view that shows the header merges.
/// </remarks>
internal sealed class ResultGroupHeader : ToggleButton
{
	/// <summary>
	/// Identifies the <see cref="FilePath"/> property.
	/// </summary>
	public static readonly DependencyProperty FilePathProperty = DependencyProperty.Register(
		nameof(FilePath),
		typeof(string),
		typeof(ResultGroupHeader),
		new PropertyMetadata(string.Empty));

	/// <summary>
	/// Identifies the <see cref="Count"/> property.
	/// </summary>
	public static readonly DependencyProperty CountProperty = DependencyProperty.Register(
		nameof(Count),
		typeof(int),
		typeof(ResultGroupHeader),
		new PropertyMetadata(0));

	/// <summary>
	/// Initializes a new instance of the <see cref="ResultGroupHeader"/> class.
	/// </summary>
	public ResultGroupHeader()
	{
		SetBinding(AutomationProperties.NameProperty, new Binding(nameof(FilePath)) { Source = this });
	}

	/// <summary>
	/// Gets or sets the path of the file: the header shows its name and its folder.
	/// </summary>
	public string FilePath
	{
		get => (string)GetValue(FilePathProperty);
		set => SetValue(FilePathProperty, value);
	}

	/// <summary>
	/// Gets or sets the number of results in the group.
	/// </summary>
	public int Count
	{
		get => (int)GetValue(CountProperty);
		set => SetValue(CountProperty, value);
	}

	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		// As in a tree: Right opens the group and Left closes it; Space and Enter toggle it.
		switch (e.Key)
		{
			case Key.Right:
				IsChecked = true;
				e.Handled = true;
				break;

			case Key.Left:
				IsChecked = false;
				e.Handled = true;
				break;

			case Key.Enter:
				IsChecked = IsChecked != true;
				e.Handled = true;
				break;

			default:
				base.OnKeyDown(e);
				break;
		}
	}
}

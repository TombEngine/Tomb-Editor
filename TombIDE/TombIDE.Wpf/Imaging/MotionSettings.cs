using System.ComponentModel;
using System.Windows;

namespace TombIDE.Wpf.Imaging;

/// <summary>
/// What Windows says about motion, for a view to bind to: <see cref="ClientAreaAnimation"/> is the "Animation effects" switch of the system, and it changes live when the user turns it on or off, so
/// a pulse that waits for it follows the setting without a restart.
/// </summary>
public sealed class MotionSettings : INotifyPropertyChanged
{
	private MotionSettings()
		=> SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;

	/// <summary>Gets the one instance.</summary>
	public static MotionSettings Instance { get; } = new();

	/// <inheritdoc/>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>Gets a value indicating whether the system plays animations in the client area of windows.</summary>
	public bool ClientAreaAnimation => SystemParameters.ClientAreaAnimation;

	private void OnSystemParameterChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ClientAreaAnimation)));
	}
}

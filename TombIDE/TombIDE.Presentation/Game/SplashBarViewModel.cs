using CommunityToolkit.Mvvm.ComponentModel;
using System;
using TombIDE.Core.Game;

namespace TombIDE.Presentation.Game;

/// <summary>
/// A choice of a setting of the splash screen with the text that the page shows for it ("Top to bottom", "Acrylic blur").
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Value">The value.</param>
/// <param name="Label">The text.</param>
public sealed record SplashChoice<T>(T Value, string Label);

/// <summary>
/// One bar of the splash screen as the page edits it (design U04): the direction of the gradient, and the start and end colour, each with its own opacity from 0 to 255. A change goes to the
/// settings of the splash screen, which are saved as they change.
/// </summary>
public sealed class SplashBarViewModel : ObservableObject
{
	private readonly Action<Func<SplashBar, SplashBar>> _edit;
	private bool _isLoading;
	private SplashGradientFlow _flow;
	private SplashColor _startColor;
	private int _startAlpha;
	private SplashColor _endColor;
	private int _endAlpha;

	/// <summary>
	/// Creates the bar.
	/// </summary>
	/// <param name="title">The title of the bar ("Top bar").</param>
	/// <param name="edit">Applies a change of the bar to the settings of the splash screen.</param>
	public SplashBarViewModel(string title, Action<Func<SplashBar, SplashBar>> edit)
	{
		Title = title;
		_edit = edit;
	}

	/// <summary>Gets the title of the bar.</summary>
	public string Title { get; }

	/// <summary>Gets or sets the direction in which the colour of the bar changes.</summary>
	public SplashGradientFlow Flow
	{
		get => _flow;
		set => Set(ref _flow, value, static (bar, flow) => bar with { Flow = flow });
	}

	/// <summary>Gets or sets the colour at the start of the bar.</summary>
	public SplashColor StartColor
	{
		get => _startColor;
		set => Set(ref _startColor, value, static (bar, color) => bar with { StartColor = color });
	}

	/// <summary>Gets or sets the opacity of the colour at the start, from 0 to 255.</summary>
	public int StartAlpha
	{
		get => _startAlpha;
		set => Set(ref _startAlpha, Math.Clamp(value, SplashSettings.MinAlpha, SplashSettings.MaxAlpha), static (bar, alpha) => bar with { StartAlpha = alpha });
	}

	/// <summary>Gets or sets the colour at the end of the bar.</summary>
	public SplashColor EndColor
	{
		get => _endColor;
		set => Set(ref _endColor, value, static (bar, color) => bar with { EndColor = color });
	}

	/// <summary>Gets or sets the opacity of the colour at the end, from 0 to 255.</summary>
	public int EndAlpha
	{
		get => _endAlpha;
		set => Set(ref _endAlpha, Math.Clamp(value, SplashSettings.MinAlpha, SplashSettings.MaxAlpha), static (bar, alpha) => bar with { EndAlpha = alpha });
	}

	/// <summary>
	/// Shows the values of a bar without changing the settings.
	/// </summary>
	/// <param name="bar">The bar.</param>
	internal void Load(SplashBar bar)
	{
		_isLoading = true;

		try
		{
			SetProperty(ref _flow, bar.Flow, nameof(Flow));
			SetProperty(ref _startColor, bar.StartColor, nameof(StartColor));
			SetProperty(ref _startAlpha, bar.StartAlpha, nameof(StartAlpha));
			SetProperty(ref _endColor, bar.EndColor, nameof(EndColor));
			SetProperty(ref _endAlpha, bar.EndAlpha, nameof(EndAlpha));
		}
		finally
		{
			_isLoading = false;
		}
	}

	private void Set<T>(ref T field, T value, Func<SplashBar, T, SplashBar> change, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
	{
		if (!SetProperty(ref field, value, name))
			return;

		if (!_isLoading)
			_edit(bar => change(bar, value));
	}
}

using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Keyboard shortcuts" of the Options window (plan phase 8): every command with its keys, a box that records the keys that are pressed, assign, remove and reset for one
/// command and for all, the notes about a command that already has the keys, and the preset with the keys of the classic TombIDE.
/// </summary>
internal sealed class KeyboardOptionsPage : IOptionsResettablePage
{
	private readonly ILocalizationService _localization;
	private readonly KeyboardPageViewModel _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="KeyboardOptionsPage"/> class.
	/// </summary>
	/// <param name="keys">The key bindings.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="classic">The keys of the classic preset.</param>
	/// <param name="logger">The log of the page.</param>
	public KeyboardOptionsPage(WorkbenchKeyBindings keys, ILocalizationService localization, IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> classic, ILogger<KeyboardPageViewModel> logger)
	{
		_localization = localization;
		_model = new KeyboardPageViewModel(keys, localization, classic, logger);
	}

	/// <inheritdoc/>
	public string Id => "Keyboard";

	/// <inheritdoc/>
	public string Title => _localization["~TombIDE.Settings.Page.Keyboard"];

	/// <inheritdoc/>
	public IReadOnlyList<string> Keywords => [_localization["~TombIDE.Settings.Keys.Keywords"]];

	/// <inheritdoc/>
	public int Order => 90;

	/// <inheritdoc/>
	public bool HasChanges => _model.HasChanges;

	/// <summary>
	/// Gets the model of the page.
	/// </summary>
	internal KeyboardPageViewModel Model => _model;

	/// <inheritdoc/>
	public Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken)
	{
		// Every command gets its default keys back and the file of the overrides goes with the change.
		_model.ResetAll();

		return _model.ApplyAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
	{
		_ = owner;

		return new KeyboardOptionsView(_model);
	}

	/// <inheritdoc/>
	public bool Search(string text)
	{
		_model.Search(text);

		return text.Trim().Length > 0 && _model.Rows.Count > 0;
	}

	/// <inheritdoc/>
	public Task<string?> ApplyAsync(CancellationToken cancellationToken)
		=> _model.ApplyAsync(cancellationToken);

	/// <inheritdoc/>
	public void Cancel()
		=> _model.Cancel();
}

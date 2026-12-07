using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Shortcuts;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Opens the one shortcut table of TombIDE from Help > Keyboard Shortcuts and the Command Center (F47), over the same sources as the keyboard page of the Studio's Options window.
/// </summary>
public sealed class ShortcutEditor : IShortcutEditor
{
	private readonly IShortcutSourceProvider _sources;
	private readonly IDialogService _dialogs;
	private readonly ILocalizationService _localization;
	private readonly Localizer _text;
	private readonly ILogger<ShortcutTableViewModel> _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShortcutEditor"/> class.
	/// </summary>
	/// <param name="sources">The shortcut sources of TombIDE.</param>
	/// <param name="dialogs">The dialog service.</param>
	/// <param name="localization">The texts of the table.</param>
	/// <param name="text">The texts of the shell.</param>
	/// <param name="logger">The log of the table.</param>
	public ShortcutEditor(IShortcutSourceProvider sources, IDialogService dialogs, ILocalizationService localization, Localizer text, ILogger<ShortcutTableViewModel> logger)
	{
		_sources = sources;
		_dialogs = dialogs;
		_localization = localization;
		_text = text;
		_logger = logger;
	}

	/// <inheritdoc/>
	public async Task ShowAsync(INotifyPropertyChanged owner)
	{
		IReadOnlyList<IShortcutSource> sources = await _sources.GetSourcesAsync(CancellationToken.None).ConfigureAwait(true);
		var table = new ShortcutTableViewModel(sources, _localization, KeyboardClassicPreset.Keys, _logger);

		_ = await _dialogs.ShowDialogAsync(owner, new ShortcutsDialogViewModel(table, _text), DialogOptions.Default).ConfigureAwait(true);
	}
}

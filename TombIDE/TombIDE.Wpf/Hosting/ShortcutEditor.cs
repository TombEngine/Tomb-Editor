using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog.Extensions.Logging;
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
	private static readonly ILoggerFactory s_loggers = new NLogLoggerFactory();

	private readonly IShortcutSourceProvider _sources;
	private readonly IDialogService _dialogs;
	private readonly ILocalizationService _localization;
	private readonly Localizer _text;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShortcutEditor"/> class.
	/// </summary>
	/// <param name="sources">The shortcut sources of TombIDE.</param>
	/// <param name="dialogs">The dialog service.</param>
	/// <param name="localization">The texts of the table.</param>
	/// <param name="text">The texts of the shell.</param>
	public ShortcutEditor(ShellShortcutSources sources, IDialogService dialogs, ILocalizationService localization, Localizer text)
	{
		_sources = sources;
		_dialogs = dialogs;
		_localization = localization;
		_text = text;
	}

	/// <inheritdoc/>
	public async Task ShowAsync(INotifyPropertyChanged owner)
	{
		IReadOnlyList<IShortcutSource> sources = await _sources.GetSourcesAsync(CancellationToken.None).ConfigureAwait(true);
		var table = new ShortcutTableViewModel(sources, _localization, KeyboardClassicPreset.Keys, s_loggers.CreateLogger<ShortcutTableViewModel>());

		_ = await _dialogs.ShowDialogAsync(owner, new ShortcutsDialogViewModel(table, _text), DialogOptions.Default).ConfigureAwait(true);
	}
}

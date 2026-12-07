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
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Opens the one shortcut table of TombIDE from Help > Keyboard Shortcuts and the Command Center (F47): the keys of the shell and of the Scripting Studio, with a project open or not.
/// </summary>
public sealed class ShortcutEditor : IShortcutEditor
{
	private static readonly ILoggerFactory s_loggers = new NLogLoggerFactory();

	private readonly WorkbenchKeyBindingsFactory _keys;
	private readonly IDialogService _dialogs;
	private readonly ILocalizationService _localization;
	private readonly Localizer _text;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShortcutEditor"/> class.
	/// </summary>
	/// <param name="keys">The key bindings of the shell.</param>
	/// <param name="dialogs">The dialog service.</param>
	/// <param name="localization">The texts of the table.</param>
	/// <param name="text">The texts of the shell.</param>
	public ShortcutEditor(WorkbenchKeyBindingsFactory keys, IDialogService dialogs, ILocalizationService localization, Localizer text)
	{
		_keys = keys;
		_dialogs = dialogs;
		_localization = localization;
		_text = text;
	}

	/// <inheritdoc/>
	public async Task ShowAsync(INotifyPropertyChanged owner, ShellCommandCatalog commands)
	{
		IReadOnlyList<IShortcutSource> sources = await GetSourcesAsync(commands, CancellationToken.None).ConfigureAwait(true);
		var table = new ShortcutTableViewModel(sources, _localization, KeyboardClassicPreset.Keys, s_loggers.CreateLogger<ShortcutTableViewModel>());

		_ = await _dialogs.ShowDialogAsync(owner, new ShortcutsDialogViewModel(table, _text), DialogOptions.Default).ConfigureAwait(true);
	}

	/// <summary>
	/// Gets the sources of the table: the keys of the shell.
	/// </summary>
	/// <param name="commands">The commands of the shell.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the key bindings.</param>
	/// <returns>The sources.</returns>
	public async Task<IReadOnlyList<IShortcutSource>> GetSourcesAsync(ShellCommandCatalog commands, CancellationToken cancellationToken)
	{
		WorkbenchKeyBindings shell = await _keys.GetAsync(cancellationToken).ConfigureAwait(true);

		return [ShellShortcutSource.Create(shell, commands)];
	}
}

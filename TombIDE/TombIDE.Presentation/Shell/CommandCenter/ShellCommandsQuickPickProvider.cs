using Nickelony.Toolkit.QuickPick;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The commands mode of the Command Center (<c>&gt;</c>): every command of the shell with its title, its category and its shortcut at the right edge. A command that cannot run now is listed
/// dimmed, so that the user finds it and sees that it is not available. Accepting a command runs it; it is the same command as the button and the key.
/// </summary>
public sealed class ShellCommandsQuickPickProvider : IQuickPickProvider
{
	private readonly ShellCommandCatalog _catalog;
	private readonly IShortcutTexts _shortcuts;
	private readonly ILocalizer _text;

	/// <summary>
	/// Creates the provider.
	/// </summary>
	/// <param name="catalog">The commands.</param>
	/// <param name="shortcuts">The shortcuts that the rows show.</param>
	/// <param name="text">The texts.</param>
	public ShellCommandsQuickPickProvider(ShellCommandCatalog catalog, IShortcutTexts shortcuts, ILocalizer text)
	{
		_catalog = catalog;
		_shortcuts = shortcuts;
		_text = text;
	}

	/// <inheritdoc/>
	public string Prefix => CommandCenterModes.Commands;

	/// <inheritdoc/>
	public string Name => _text["Shell.CommandCenter.Commands.Name"];

	/// <inheritdoc/>
	public string Placeholder => _text["Shell.CommandCenter.Commands.Placeholder"];

	/// <inheritdoc/>
	public string EmptyText => _text["Shell.CommandCenter.Commands.Empty"];

	/// <inheritdoc/>
	public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
	{
		string category = _catalog.GetCategory();
		IReadOnlyList<QuickPickItem> items =
		[
			.. _catalog.Commands.Select(command => new QuickPickItem(command.Id, _catalog.GetTitle(command))
			{
				Description = category,
				IconKey = command.IconKey,
				TrailingText = _shortcuts.Get(command.Id) is { Length: > 0 } shortcut ? shortcut : null,
				IsEnabled = command.CanRun
			})
		];

		return Task.FromResult(items);
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
	{
		if (_catalog.Find(request.Item.Key) is { } command && command.CanRun)
			command.Command.Execute(null);

		return Task.CompletedTask;
	}
}

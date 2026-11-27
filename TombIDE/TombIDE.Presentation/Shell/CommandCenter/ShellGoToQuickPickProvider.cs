using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.Localization;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The first mode of the Command Center: the pages of the project in front (Level Manager, Script, Plugins, Utilities) and the start page. The mode that lists files joins it when the
/// Scripting Studio is hosted (step 8.1), and takes over the empty prefix for the project in Script mode.
/// </summary>
public sealed class ShellGoToQuickPickProvider : IQuickPickProvider
{
	private const string StartPageKey = "start-page";
	private const string PagePrefix = "page:";

	private readonly ShellViewModel _shell;
	private readonly ILocalizer _text;

	/// <summary>
	/// Creates the provider.
	/// </summary>
	/// <param name="shell">The shell whose pages the mode lists.</param>
	/// <param name="text">The texts.</param>
	public ShellGoToQuickPickProvider(ShellViewModel shell, ILocalizer text)
	{
		_shell = shell;
		_text = text;
	}

	/// <inheritdoc/>
	public string Prefix => CommandCenterModes.GoTo;

	/// <inheritdoc/>
	public string Name => _text["Shell.CommandCenter.GoTo.Name"];

	/// <inheritdoc/>
	public string Placeholder => _text["Shell.CommandCenter.GoTo.Placeholder"];

	/// <inheritdoc/>
	public string EmptyText => _text["Shell.CommandCenter.GoTo.Empty"];

	/// <inheritdoc/>
	public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
	{
		var items = new List<QuickPickItem>();

		if (_shell.ActiveSession is { } session)
		{
			foreach (string pageId in session.GetModePageIds())
			{
				string title = _text[session.GetPageTitleKey(pageId) ?? pageId];

				items.Add(new QuickPickItem(PagePrefix + pageId, _text.Format("Shell.CommandCenter.GoTo.Page", title))
				{
					Description = session.Name,
					IconKey = session.GetPageIconKey(pageId),
					SearchAliases = [title]
				});
			}
		}

		items.Add(new QuickPickItem(StartPageKey, _text["Shell.Switcher.StartPage"]) { IconKey = "ide.logo" });

		return Task.FromResult<IReadOnlyList<QuickPickItem>>(items);
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
	{
		string key = request.Item.Key;

		if (key == StartPageKey)
			_shell.ShowStartPage();
		else if (key.StartsWith(PagePrefix, StringComparison.Ordinal))
			_ = _shell.ActiveSession?.NavigateTo(key[PagePrefix.Length..]);

		return Task.CompletedTask;
	}
}

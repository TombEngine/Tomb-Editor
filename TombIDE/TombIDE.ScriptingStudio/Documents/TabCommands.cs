using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What a user does with the tabs of the editor (plan T47f): close the others, the tabs to the right or the saved ones, pin and unpin, step to the
/// tab used before, and show the file in its folder.
/// </summary>
/// <remarks>
/// <para>
/// The commands act on the active tab: the tab menu makes the tab that was pressed the active one first. Closing goes through the
/// <c>EditorTabCloser</c> and asks the question of <see cref="DocumentCloseConfirmation"/> before the last tab of a document with unsaved text goes;
/// the rules spare the pinned tabs (pinning is the user's way to keep a tab), and a refused question stops the rule at that tab. The close commands
/// are interactive for that reason. Pinned tabs are kept in <c>tabs.json</c> by the session.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its commands and disposes the handle with the scope. The keys are declared up front by
/// <see cref="TabKeyBindings"/>. <see cref="ContextMenu"/> is the menu of a tab, which keeps the entries of WinForms (Save, Close, Open Containing
/// Folder; parity inventory 1d) and adds the rules and the pin.
/// </para>
/// </remarks>
internal sealed class TabCommands(CommandHost host, DocumentSession documents, IFileShell shell, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	// The commands of the tab menu in order; a null is a separator.
	private static readonly string?[] s_menu =
	[
		StudioCommandIds.FileSave,
		StudioCommandIds.TabClose,
		null,
		StudioCommandIds.TabCloseOthers,
		StudioCommandIds.TabCloseToTheRight,
		StudioCommandIds.TabCloseSaved,
		StudioCommandIds.FileCloseAll,
		null,
		StudioCommandIds.TabKeepOpen,
		StudioCommandIds.TabPin,
		StudioCommandIds.TabUnpin,
		null,
		StudioCommandIds.ViewCode,
		StudioCommandIds.ViewDesigner,
		null,
		StudioCommandIds.TabOpenContainingFolder
	];

	/// <summary>
	/// Gets the entries of the context menu of a tab.
	/// </summary>
	public static IReadOnlyList<ContextMenuEntry> ContextMenu { get; } = [.. s_menu.Select(static id => id is null ? ContextMenuEntry.Separator : ContextMenuEntry.ForCommand(id))];

	/// <summary>
	/// Gets the ids of the commands of the context menu of a tab, in menu order.
	/// </summary>
	public static IReadOnlyList<string> ContextMenuCommandIds { get; } = [.. s_menu.OfType<string>()];

	private IDisposable? _registration;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.tabs", CreateCommands());

		documents.Layout.Changed += HandleChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		documents.Layout.Changed -= HandleChanged;
		_registration?.Dispose();
	}

	private void HandleChanged(object? sender, EventArgs e)
		=> host.RaiseCommandStateChanged();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		// The explicit Close of the tab menu closes a pinned tab too; Ctrl+W and File > Close (FileClose) leave it.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabClose, CommandKind.Interactive, (_, cancellationToken) => CloseAsync(static (closer, tab) => closer.CloseAsync(tab)))
			.WithAvailability(() => ActiveTabOrReason().Reason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabCloseOthers, CommandKind.Interactive, (_, cancellationToken) => CloseAsync(static (closer, tab) => closer.CloseOthersAsync(tab)))
			.WithAvailability(() => NeedsSiblings());

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabCloseToTheRight, CommandKind.Interactive, (_, cancellationToken) => CloseAsync(static (closer, tab) => closer.CloseToTheRightAsync(tab)))
			.WithAvailability(() => ReasonFor(tab => IsLastOfItsGroup(tab) ? localization["~TombIDE.Tabs.NothingToTheRight"] : null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabCloseSaved, CommandKind.Interactive, (_, cancellationToken) => CloseAsync(static (closer, _) => closer.CloseSavedAsync()))
			.WithAvailability(() => ActiveTabOrReason().Reason);

		// A tab that is kept has nothing to keep, so the menus hide the command for it, as VS Code does.
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabKeepOpen, CommandKind.Action, (_, _) => Run(tab => documents.Layout.KeepOpen(tab)))
			.WithAvailability(() => ActiveTabOrReason().Reason)
			.WithSupport(() => documents.Layout.ActiveTab is not { IsPreview: false });

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabPin, CommandKind.Action, (_, _) => Run(tab => documents.Layout.Pin(tab)))
			.WithAvailability(() => ReasonFor(tab => tab.IsPinned ? localization["~TombIDE.Tabs.AlreadyPinned"] : null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabUnpin, CommandKind.Action, (_, _) => Run(tab => documents.Layout.Unpin(tab)))
			.WithAvailability(() => ReasonFor(tab => !tab.IsPinned ? localization["~TombIDE.Tabs.NotPinned"] : null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabRecent, CommandKind.Action, (_, _) => Run(_ => documents.Layout.ActivateRecent(1)))
			.WithAvailability(() => NeedsSiblings());

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabLeastRecent, CommandKind.Action, (_, _) => Run(_ => documents.Layout.ActivateRecent(-1)))
			.WithAvailability(() => NeedsSiblings());

		// The tabs in the order of the strip, as the tab control of WinForms switched them (parity recheck P27).
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabNext, CommandKind.Action, (_, _) => Run(tab => ActivateBeside(tab, 1)))
			.WithAvailability(() => NeedsSiblings());

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabPrevious, CommandKind.Action, (_, _) => Run(tab => ActivateBeside(tab, -1)))
			.WithAvailability(() => NeedsSiblings());

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.TabOpenContainingFolder, CommandKind.Action, (_, _) => Run(OpenContainingFolder))
			.WithAvailability(() => ReasonFor(tab => tab.DocumentUri.LocalPath is null ? localization["~TombIDE.Tabs.NoFile"] : null));
	}

	private async Task CloseAsync(Func<EditorTabCloser, EditorTab, Task<EditorTabCloseResult>> close)
	{
		if (documents.Layout.ActiveTab is not { } tab)
			return;

		// A declined question stops the rule at that tab and is not a failure: the user kept the tab.
		_ = await close(documents.Closer, tab).ConfigureAwait(true);
	}

	// The tab beside the active one in its group, wrapping at both ends.
	private void ActivateBeside(EditorTab tab, int step)
	{
		if (tab.Group is not { Tabs.Count: > 1 } group)
			return;

		int index = IndexOf(group.Tabs, tab);

		if (index >= 0)
			documents.Layout.Activate(group.Tabs[(index + step + group.Tabs.Count) % group.Tabs.Count]);
	}

	private static int IndexOf(IReadOnlyList<EditorTab> tabs, EditorTab tab)
	{
		for (int i = 0; i < tabs.Count; i++)
		{
			if (ReferenceEquals(tabs[i], tab))
				return i;
		}

		return -1;
	}

	private void OpenContainingFolder(EditorTab tab)
	{
		// The command is available only for a tab with a file (NoFileReason); a tab without one does nothing.
		if (tab.DocumentUri.LocalPath is { } path)
			shell.OpenContainingFolder(path);
	}

	private Task Run(Action<EditorTab> action)
	{
		if (documents.Layout.ActiveTab is { } tab)
			action(tab);

		return Task.CompletedTask;
	}

	private (EditorTab? Tab, string? Reason) ActiveTabOrReason()
		=> documents.Layout.ActiveTab is { } tab ? (tab, null) : (null, localization["~TombIDE.Tabs.NoTab"]);

	// Why a command cannot run for the active tab: there is none, or the check of the tab says so. The active tab is read once.
	private string? ReasonFor(Func<EditorTab, string?> check)
	{
		(EditorTab? tab, string? reason) = ActiveTabOrReason();

		return tab is null ? reason : check(tab);
	}

	private string? NeedsSiblings()
		=> ReasonFor(tab => tab.Group is { } group && group.Tabs.Count > 1 ? null : localization["~TombIDE.Tabs.NoOtherTab"]);

	private static bool IsLastOfItsGroup(EditorTab tab)
		=> tab.Group is not { } group || group.Tabs.Count == 0 || ReferenceEquals(group.Tabs[^1], tab);
}

/// <summary>
/// The default keys of the tab commands: Ctrl+Tab shows the tab used before and Ctrl+Shift+Tab the tab used least recently, and Ctrl+PageDown and Ctrl+PageUp show the next and the
/// previous tab of the strip. They are in the global tier, so they work from every pane.
/// </summary>
internal sealed class TabKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.TabRecent, KeyScope.Global, new KeyStroke(KeyCode.Tab, KeyModifiers.Control));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.TabLeastRecent, KeyScope.Global, new KeyStroke(KeyCode.Tab, KeyModifiers.Control | KeyModifiers.Shift));

		// Ctrl+PageDown and Ctrl+PageUp go by the order of the strip, as the tab control of WinForms did and as VS Code does (Next and Previous Editor).
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.TabNext, KeyScope.Global, new KeyStroke(KeyCode.PageDown, KeyModifiers.Control));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.TabPrevious, KeyScope.Global, new KeyStroke(KeyCode.PageUp, KeyModifiers.Control));
	}
}

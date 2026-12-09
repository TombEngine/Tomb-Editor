using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The plumbing of the reference group (plan T18, 2.6): the editor group beside the code that shows a looked-up reference, and the code group
/// that every "open file" goes to. It sits on the neutral <see cref="EditorLayout"/> and knows no view of a reference: a reference tab is a tab
/// whose tag is a <see cref="ReferenceTabContent"/>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><b>Code group.</b> The active group unless it is the reference group, else the last group that was active and was not the
/// reference group, tracked on every change of the layout. Opening a file while the reference group is active lands in the code group
/// (<see cref="IEditorGroupPolicy"/>).</description></item>
/// <item><description><b>Lookups.</b> The first lookup puts the reference in a new group beside the code group, on the remembered side (right by
/// default), and leaves the focus in the code; later lookups use the same group, and a preview reference tab is replaced by the next one. A lookup
/// never replaces a code tab: the reference opens into a new group (<c>EditorLayout.OpenBeside</c>), so the preview tab of the code group stays. The tab of a reference that the user
/// kept (a double click) stays and the next lookup opens beside it.</description></item>
/// <item><description><b>Normalization.</b> A code tab that was dragged into the reference group goes back to the code group, and a reference tab
/// that was dragged into a code group goes to the reference group, so the two never mix.</description></item>
/// <item><description><b>Memory.</b> The id of the group and its side (derived from where the group stands beside the code) are written to the layout
/// state of the project. A group that loses its last tab leaves the layout on its own and the reference group is none again; the side is kept.</description></item>
/// </list>
/// </remarks>
internal sealed class ReferenceGroupService : IEditorGroupPolicy, IStudioStartupStep, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILogger _logger;

	private EditorGroup _codeGroup;
	private EditorGroup? _referenceGroup;
	private bool _isNormalizing;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ReferenceGroupService"/> class and sets itself as the group policy of the session.
	/// </summary>
	/// <param name="documents">The documents whose layout the service watches.</param>
	/// <param name="dispatcher">The UI dispatcher, which runs the correction of the focus after the dock settled.</param>
	/// <param name="logger">The logger.</param>
	public ReferenceGroupService(DocumentSession documents, IUiDispatcher dispatcher, ILogger<ReferenceGroupService> logger)
	{
		_documents = documents;
		_dispatcher = dispatcher;
		_logger = logger;
		_codeGroup = documents.Layout.ActiveGroup;

		documents.GroupPolicy = this;
		documents.Layout.Changed += HandleLayoutChanged;
	}

	/// <summary>
	/// Gets the group that every "open file" targets: never the reference group.
	/// </summary>
	public EditorGroup CodeGroup
	{
		get
		{
			Track();

			return _codeGroup;
		}
	}

	/// <summary>
	/// Gets the reference group, or <see langword="null"/> while no reference is open.
	/// </summary>
	public EditorGroup? ReferenceGroup
	{
		get
		{
			Track();

			return _referenceGroup;
		}
	}

	/// <summary>
	/// Gets the side of the code that a new reference group opens on: where the last one stood, right at first.
	/// </summary>
	public EditorSplitDirection Side { get; private set; } = EditorSplitDirection.Right;

	/// <summary>
	/// Shows a reference beside the code.
	/// </summary>
	/// <param name="uri">The URI of the reference (see <see cref="ReferenceUri"/>).</param>
	/// <param name="content">The description view and the title of the tab.</param>
	/// <param name="activate">Whether the reference tab takes the focus; by default the focus stays in the code.</param>
	/// <param name="keep">
	/// Whether the tab is kept (not a preview tab): a later lookup opens beside it instead of replacing it, and opening the same URI again shows
	/// the tab that is there.
	/// </param>
	/// <param name="index">The place of a new tab in the strip of the group, or <see langword="null"/> for the end; a preview tab that replaces another takes its place.</param>
	/// <returns>The reference tab.</returns>
	public EditorTab Open(DocumentUri uri, ReferenceTabContent content, bool activate = false, bool keep = false, int? index = null)
	{
		ArgumentNullException.ThrowIfNull(uri);
		ArgumentNullException.ThrowIfNull(content);

		EditorLayout layout = _documents.Layout;
		EditorTab? previous = layout.ActiveTab;
		EditorTab tab;

		if (ReferenceGroup is { } existing)
		{
			// The open preview tab of the group is replaced, and the tab is shown without leaving the code.
			tab = layout.Open(uri, tag: content, group: existing, activate: false, index: index, isPreview: !keep);
			layout.Select(tab);
		}
		else
		{
			// The reference opens in a group of its own beside the code, so the preview tab of the code group stays (a lookup never replaces a
			// code tab) and the active group stays the code group.
			_isNormalizing = true;

			try
			{
				tab = layout.OpenBeside(uri, CodeGroup, Side, tag: content, activate: false, isPreview: !keep);
				_referenceGroup = tab.Group;
			}
			finally
			{
				_isNormalizing = false;
			}
		}

		if (activate)
			layout.Activate(tab);
		else
			KeepFocusIn(previous);

		return tab;
	}

	/// <summary>
	/// Finds the tab that shows a reference.
	/// </summary>
	/// <param name="uri">The URI of the reference.</param>
	/// <returns>The tab, or <see langword="null"/> when the reference group does not show it.</returns>
	public EditorTab? Find(DocumentUri uri)
		=> ReferenceGroup?.Tabs.FirstOrDefault(tab => tab.DocumentUri.Equals(uri));

	/// <summary>
	/// Captures the reference group for the state of the project.
	/// </summary>
	/// <returns>The id of the group and its side.</returns>
	public ReferenceGroupState Capture()
		=> new(ReferenceGroup?.Id, Side.ToString());

	/// <summary>
	/// Restores the side, and the group when the layout has it again.
	/// </summary>
	/// <param name="state">The saved state, or <see langword="null"/> for none.</param>
	public void Restore(ReferenceGroupState? state)
	{
		if (state is null)
			return;

		if (Enum.TryParse(state.Side, ignoreCase: true, out EditorSplitDirection side) && Enum.IsDefined(side))
			Side = side;

		// Reference tabs are not saved, so the group is back only when the arrangement still holds one of references.
		if (state.GroupId is { } id && _documents.Layout.Groups.FirstOrDefault(group => group.Id == id) is { } found && found.Tabs.Count > 0 && found.Tabs.All(IsReference))
			_referenceGroup = found;
	}

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
		=> Task.CompletedTask;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;
		_documents.Layout.Changed -= HandleLayoutChanged;
		_documents.GroupPolicy = null;
	}

	// The dock builds the pane of a new group after the layout changed, and an AvalonDock document that is added becomes the active content, which the layout follows. A
	// lookup leaves the focus in the code (the status bar, the Edit menu and the next F12 keep their editor), so the tab that was active is made active again once the dock
	// has settled; a tab that the user chose meanwhile is left alone.
	private void KeepFocusIn(EditorTab? previous)
	{
		// A reference tab that is active says nothing about where the focus is (the catalog pane keeps the last one active), so it is not given back.
		if (previous is null || IsReference(previous))
			return;

		EditorLayout layout = _documents.Layout;

		// Context idle is below every input, render and layout work, so the dock has built the pane and taken the activation by then.
		_dispatcher.Post(() =>
		{
			if (_isDisposed || !previous.IsOpen || layout.ActiveTab is not { } now || ReferenceEquals(now, previous))
				return;

			// Only the reference tab that the lookup opened is moved away from; any other change is the user's.
			if (IsReference(now))
				layout.Activate(previous);
		}, UiDispatcherPriority.ContextIdle);
	}

	private static bool IsReference(EditorTab tab)
		=> tab.Tag is ReferenceTabContent;

	private void HandleLayoutChanged(object? sender, EventArgs e)
	{
		if (_isNormalizing)
			return;

		Track();
		Normalize();
	}

	// The reference group leaves the layout with its last tab; the code group is the active group unless that is the reference group.
	private void Track()
	{
		IReadOnlyList<EditorGroup> groups = _documents.Layout.Groups;

		if (_referenceGroup is not null && !groups.Contains(_referenceGroup))
			_referenceGroup = null;

		EditorGroup active = _documents.Layout.ActiveGroup;

		if (!ReferenceEquals(active, _referenceGroup))
			_codeGroup = active;
		else if (!groups.Contains(_codeGroup))
			_codeGroup = groups.FirstOrDefault(group => !ReferenceEquals(group, _referenceGroup)) ?? active;

		if (_referenceGroup is not null)
			Side = SideOf(_referenceGroup) ?? Side;
	}

	// Where the reference group stands beside the code: from the orientation of its parent split and its place in it.
	private static EditorSplitDirection? SideOf(EditorGroup group)
	{
		if (group.Parent is not { } split)
			return null;

		int index = split.Children.ToList().IndexOf(group);

		return split.Orientation == EditorSplitOrientation.Columns
			? index == 0 ? EditorSplitDirection.Left : EditorSplitDirection.Right
			: index == 0 ? EditorSplitDirection.Up : EditorSplitDirection.Down;
	}

	// A code tab that landed in the reference group goes back to the code group, and a reference tab that landed in a code group goes to the
	// reference group (made beside the code when there is none).
	private void Normalize()
	{
		EditorLayout layout = _documents.Layout;
		EditorTab[] misplaced =
		[
			.. layout.Groups.SelectMany(static group => group.Tabs.Select(tab => (group, tab)))
				.Where(pair => ReferenceEquals(pair.group, _referenceGroup) != IsReference(pair.tab))
				.Select(static pair => pair.tab)
		];

		if (misplaced.Length == 0)
			return;

		_isNormalizing = true;

		try
		{
			foreach (EditorTab tab in misplaced.Where(static tab => tab.IsOpen))
			{
				if (IsReference(tab))
				{
					if (_referenceGroup is { } reference)
						layout.Move(tab, reference);
					else
						_referenceGroup = layout.MoveToNewGroup(tab, tab.Group ?? _codeGroup, Side);
				}
				else
				{
					layout.Move(tab, _codeGroup);
				}
			}
		}
		catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
		{
			_logger.LogWarning(exception, "The tabs of the reference group could not be put back in their groups.");
		}
		finally
		{
			_isNormalizing = false;
		}
	}
}

/// <summary>
/// The reference group in the layout state of a project (plan 2.6): the id of the group and the side of the code it stands on.
/// </summary>
/// <param name="GroupId">The id of the group, or <see langword="null"/> when no reference was open.</param>
/// <param name="Side">The side, as the name of an <see cref="EditorSplitDirection"/>.</param>
internal sealed record ReferenceGroupState(string? GroupId, string Side);

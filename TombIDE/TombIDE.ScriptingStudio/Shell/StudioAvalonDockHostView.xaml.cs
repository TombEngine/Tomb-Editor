#nullable enable

using AvalonDock;
using AvalonDock.Core;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using DarkUI.WPF.AvalonDock;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.Shared.Docking;
using TombLib.Scripting.UI.Editors;

namespace TombIDE.ScriptingStudio.Shell;

public partial class StudioAvalonDockHostView : UserControl
{
	private readonly Dictionary<string, LayoutAnchorable> _anchorablesByKey = new(StringComparer.Ordinal);
	private readonly Dictionary<string, UIElement> _contentElementsByKey = new(StringComparer.Ordinal);
	private readonly Dictionary<LayoutDocument, IEditorControl> _editorsByDocument = [];
	private readonly Dictionary<IEditorControl, LayoutDocument> _documentsByEditor = [];
	private readonly Dictionary<IEditorControl, UIElement> _documentElementsByEditor = [];
	private readonly IEditorDocumentController _documentController;
	private readonly IReadOnlyDictionary<string, StudioDockPane> _panesByKey;
	private bool _syncingDocumentSelection;
	private bool _syncingTabSelection;
	private Action<Window> _enableKeyboardInterop = ElementHost.EnableModelessKeyboardInterop;

	public StudioAvalonDockHostView(IEditorDocumentController documentController, IReadOnlyCollection<StudioDockPane> panes)
	{
		InitializeComponent();

		_documentController = documentController ?? throw new ArgumentNullException(nameof(documentController));
		_panesByKey = (panes ?? throw new ArgumentNullException(nameof(panes)))
			.ToDictionary(static pane => pane.SerializationKey, StringComparer.Ordinal);

		DockingManager.ActiveContentChanged += DockingManager_ActiveContentChanged;
		DockFloatingWindows.Observe(DockingManager, window => _enableKeyboardInterop(window));
		FloatingWindowRescuer.Attach(DockingManager);

		_documentController.FileOpened += DocumentController_FileOpened;
		_documentController.EditorClosed += DocumentController_EditorClosed;
		_documentController.EditorTitleChanged += DocumentController_EditorTitleChanged;
		_documentController.CurrentEditorChanged += DocumentController_CurrentEditorChanged;
	}

	/// <summary>
	/// Gets or sets how a floating window gets keyboard input. The studio lives in a WinForms <see cref="ElementHost"/>,
	/// whose message loop does not pump keys to a WPF window it does not own, so every floating window needs
	/// <see cref="ElementHost.EnableModelessKeyboardInterop"/>. Tests replace it.
	/// </summary>
	internal Action<Window> EnableKeyboardInterop
	{
		get => _enableKeyboardInterop;
		set => _enableKeyboardInterop = value ?? throw new ArgumentNullException(nameof(value));
	}

	public bool IsPaneVisible(StudioDockPane? pane)
	{
		if (pane is null)
			return false;

		return _anchorablesByKey.TryGetValue(pane.SerializationKey, out LayoutAnchorable? anchorable)
			&& anchorable.IsVisible;
	}

	public void DetachDocumentController()
	{
		DockingManager.ActiveContentChanged -= DockingManager_ActiveContentChanged;
		_documentController.FileOpened -= DocumentController_FileOpened;
		_documentController.EditorClosed -= DocumentController_EditorClosed;
		_documentController.EditorTitleChanged -= DocumentController_EditorTitleChanged;
		_documentController.CurrentEditorChanged -= DocumentController_CurrentEditorChanged;
	}

	public bool EnsurePane(StudioDockPane? pane)
	{
		if (pane is null)
			return false;

		if (_anchorablesByKey.ContainsKey(pane.SerializationKey))
			return true;

		LayoutAnchorable? anchorable = CreateAnchorable(pane.SerializationKey, isSelected: false);

		if (anchorable is null)
			return false;

		anchorable.AddToLayout(DockingManager, pane.DefaultLocation switch
		{
			StudioDockPaneLocation.Left => AnchorableShowStrategy.Left,
			StudioDockPaneLocation.Right => AnchorableShowStrategy.Right,
			_ => AnchorableShowStrategy.Bottom
		});

		// AddToLayout creates the pane at AvalonDock's own minimum size.
		if (anchorable.Parent is LayoutAnchorablePane parentPane)
		{
			if (pane.DefaultLocation == StudioDockPaneLocation.Bottom)
				parentPane.DockHeight = new GridLength(pane.DefaultSize.Height, GridUnitType.Pixel);
			else
				parentPane.DockWidth = new GridLength(pane.DefaultSize.Width, GridUnitType.Pixel);

			ApplyPaneMinimum(parentPane);
		}

		return true;
	}

	public void RestoreDefaultLayout(DockPanelState legacyLayout, Action? onLayoutRestored = null)
	{
		DockingManager.Layout = CreateLayoutRoot(legacyLayout);
		ApplyPaneSizing();
		SynchronizeDocumentsFromController();
		onLayoutRestored?.Invoke();
	}

	public void RestoreLayout(string? layoutXml, DockPanelState legacyLayout, Action? onLayoutRestored = null)
	{
		if (string.IsNullOrWhiteSpace(layoutXml))
		{
			RestoreDefaultLayout(legacyLayout, onLayoutRestored);
			return;
		}

		try
		{
			DockingManager.Layout = CreateLayoutRoot(legacyLayout);

			var serializer = new XmlLayoutSerializer(DockingManager);
			serializer.LayoutSerializationCallback += Serializer_LayoutSerializationCallback;
			using var stringReader = new StringReader(layoutXml);
			serializer.Deserialize(stringReader);

			ApplyPaneSizing();
			SynchronizeDocumentsFromController();
			onLayoutRestored?.Invoke();
		}
		catch
		{
			RestoreDefaultLayout(legacyLayout, onLayoutRestored);
		}
	}

	public string SaveLayout()
	{
		if (DockingManager.Layout is null)
			return string.Empty;

		var serializer = new XmlLayoutSerializer(DockingManager);
		using var stringWriter = new StringWriter();
		serializer.Serialize(stringWriter);
		return stringWriter.ToString();
	}

	public bool ShowPane(StudioDockPane? pane)
	{
		if (!EnsurePane(pane) || !_anchorablesByKey.TryGetValue(pane!.SerializationKey, out LayoutAnchorable? anchorable))
			return false;

		anchorable.Show();
		anchorable.IsActive = true;
		FloatingWindowRescuer.RescueAll(DockingManager);
		return anchorable.IsVisible;
	}

	public bool TogglePane(StudioDockPane? pane)
	{
		if (!EnsurePane(pane) || !_anchorablesByKey.TryGetValue(pane!.SerializationKey, out LayoutAnchorable? anchorable))
			return false;

		if (anchorable.IsVisible)
		{
			anchorable.Hide();
		}
		else
		{
			anchorable.Show();
			anchorable.IsActive = true;
			FloatingWindowRescuer.RescueAll(DockingManager);
		}

		return anchorable.IsVisible;
	}

	private LayoutAnchorable? CreateAnchorable(string contentId, bool isSelected)
	{
		if (!_panesByKey.TryGetValue(contentId, out StudioDockPane? pane))
			return null;

		var anchorable = new LayoutAnchorable
		{
			CanAutoHide = true,
			CanClose = false,
			CanFloat = true,
			CanHide = true,
			Content = GetContentElement(pane),
			ContentId = pane.SerializationKey,
			IsSelected = isSelected,
			Title = pane.Title
		};

		// A floating window opens at the default size of the pane.
		if (pane.DefaultSize.Width > 0)
			anchorable.FloatingWidth = Math.Max(anchorable.FloatingWidth, pane.DefaultSize.Width);

		if (pane.DefaultSize.Height > 0)
			anchorable.FloatingHeight = Math.Max(anchorable.FloatingHeight, pane.DefaultSize.Height);

		DockFlyoutSizing.Apply(anchorable, pane.MinimumSize, pane.DefaultSize);

		_anchorablesByKey[pane.SerializationKey] = anchorable;
		return anchorable;
	}

	private LayoutAnchorablePaneGroup? CreateAnchorablePaneGroup(DockPanelState legacyLayout, DarkDockArea area)
	{
		List<DockRegionState> regions = legacyLayout.Regions?
			.Where(region => region.Area == area)
			.ToList() ?? [];

		if (regions.Count == 0)
			return null;

		bool isBottom = area == DarkDockArea.Bottom;

		var paneGroup = new LayoutAnchorablePaneGroup
		{
			Orientation = isBottom ? Orientation.Horizontal : Orientation.Vertical
		};

		// The group has the size across its axis (width of a side column, height of the bottom row); the panes
		// inside it share the group along its axis, in proportion to the size the layout gives them.
		double groupExtent = 0.0;

		foreach (DockRegionState region in regions)
		{
			foreach (DockGroupState group in region.Groups ?? [])
			{
				var pane = new LayoutAnchorablePane();

				foreach (string contentId in group.Contents ?? [])
				{
					// A pane appears once; a default layout that lists it in two groups keeps the first.
					if (_anchorablesByKey.ContainsKey(contentId))
						continue;

					LayoutAnchorable? anchorable = CreateAnchorable(contentId, string.Equals(group.VisibleContent, contentId, StringComparison.Ordinal));

					if (anchorable is not null)
						pane.Children.Add(anchorable);
				}

				if (pane.Children.Count == 0)
					continue;

				double weight = isBottom ? region.Size.Width : region.Size.Height;

				if (isBottom)
					pane.DockWidth = new GridLength(weight > 0.0 ? weight : 1.0, GridUnitType.Star);
				else
					pane.DockHeight = new GridLength(weight > 0.0 ? weight : 1.0, GridUnitType.Star);

				groupExtent = Math.Max(groupExtent, GetGroupExtent(region, pane, isBottom));
				ApplyPaneMinimum(pane);

				paneGroup.Children.Add(pane);
			}
		}

		if (paneGroup.Children.Count == 0)
			return null;

		if (isBottom)
			paneGroup.DockHeight = new GridLength(groupExtent, GridUnitType.Pixel);
		else
			paneGroup.DockWidth = new GridLength(groupExtent, GridUnitType.Pixel);

		return paneGroup;
	}

	private double GetGroupExtent(DockRegionState region, LayoutAnchorablePane pane, bool isBottom)
	{
		double requested = isBottom ? region.Size.Height : region.Size.Width;

		if (requested > 0.0)
			return requested;

		// The layout gives no size: use what the panes in the group ask for.
		return pane.Children
			.OfType<LayoutAnchorable>()
			.Select(anchorable => _panesByKey.TryGetValue(anchorable.ContentId, out StudioDockPane? definition)
				? (isBottom ? definition.DefaultSize.Height : definition.DefaultSize.Width)
				: 0.0)
			.DefaultIfEmpty(0.0)
			.Max();
	}

	/// <summary>
	/// Gives every pane its minimum size and every anchorable its flyout size. AvalonDock does not write them into
	/// a saved layout, so this runs after every restore, and after a pane is added to the layout.
	/// </summary>
	private void ApplyPaneSizing()
	{
		if (DockingManager.Layout is null)
			return;

		foreach (LayoutAnchorable anchorable in DockingManager.Layout.Descendents().OfType<LayoutAnchorable>().ToList())
		{
			if (_panesByKey.TryGetValue(anchorable.ContentId, out StudioDockPane? pane))
				DockFlyoutSizing.Apply(anchorable, pane.MinimumSize, pane.DefaultSize);
		}

		foreach (LayoutAnchorablePane pane in DockingManager.Layout.Descendents().OfType<LayoutAnchorablePane>().ToList())
			ApplyPaneMinimum(pane);
	}

	private void ApplyPaneMinimum(LayoutAnchorablePane pane)
	{
		double minWidth = 0.0;
		double minHeight = 0.0;

		foreach (LayoutAnchorable anchorable in pane.Children.OfType<LayoutAnchorable>())
		{
			if (!_panesByKey.TryGetValue(anchorable.ContentId, out StudioDockPane? definition))
				continue;

			minWidth = Math.Max(minWidth, definition.MinimumSize.Width);
			minHeight = Math.Max(minHeight, definition.MinimumSize.Height);
		}

		// Keep the panes from collapsing to nothing after a minimize or a layout reset.
		if (minWidth > 0.0)
			pane.DockMinWidth = minWidth;

		if (minHeight > 0.0)
			pane.DockMinHeight = minHeight;
	}

	private LayoutRoot CreateLayoutRoot(DockPanelState legacyLayout)
	{
		_anchorablesByKey.Clear();
		_editorsByDocument.Clear();
		_documentsByEditor.Clear();

		var rootPanel = new LayoutPanel
		{
			Orientation = Orientation.Horizontal
		};

		LayoutAnchorablePaneGroup? leftPaneGroup = CreateAnchorablePaneGroup(legacyLayout, DarkDockArea.Left);

		if (leftPaneGroup is not null)
			rootPanel.Children.Add(leftPaneGroup);

		var centerPanel = new LayoutPanel
		{
			Orientation = Orientation.Vertical
		};

		var documentPane = new LayoutDocumentPane();
		centerPanel.Children.Add(documentPane);

		LayoutAnchorablePaneGroup? bottomPaneGroup = CreateAnchorablePaneGroup(legacyLayout, DarkDockArea.Bottom);

		if (bottomPaneGroup is not null)
			centerPanel.Children.Add(bottomPaneGroup);

		rootPanel.Children.Add(centerPanel);

		LayoutAnchorablePaneGroup? rightPaneGroup = CreateAnchorablePaneGroup(legacyLayout, DarkDockArea.Right);

		if (rightPaneGroup is not null)
			rootPanel.Children.Add(rightPaneGroup);

		return new LayoutRoot
		{
			RootPanel = rootPanel
		};
	}

	private void SynchronizeDocumentsFromController()
	{
		List<IEditorControl> currentEditors = [.. _documentController.GetOpenEditors()];

		foreach (IEditorControl removedEditor in _documentsByEditor.Keys.Except(currentEditors).ToList())
			RemoveDocument(removedEditor);

		foreach (IEditorControl editor in currentEditors)
			EnsureDocument(editor);

		SynchronizeSelectedDocumentFromController();
	}

	private LayoutDocument EnsureDocument(IEditorControl editor)
	{
		if (_documentsByEditor.TryGetValue(editor, out LayoutDocument? existingDocument))
		{
			UpdateDocumentTitle(editor);
			return existingDocument;
		}

		UIElement contentElement = GetDocumentContentElement(editor);

		LayoutDocumentPane documentPane = GetDocumentPane()
			?? throw new InvalidOperationException("Unable to locate the AvalonDock document pane.");

		var document = new LayoutDocument
		{
			CanClose = true,
			CanFloat = true,
			Content = contentElement,
			ContentId = CreateDocumentContentId(editor),
			Title = _documentController.GetDocumentTitle(editor)
		};

		document.Closing += Document_Closing;
		document.IsSelectedChanged += Document_IsSelectedChanged;

		_documentsByEditor[editor] = document;
		_editorsByDocument[document] = editor;
		documentPane.Children.Add(document);

		return document;
	}

	private UIElement GetDocumentContentElement(IEditorControl editor)
	{
		if (_documentElementsByEditor.TryGetValue(editor, out UIElement? existingElement))
			return existingElement;

		UIElement element = editor switch
		{
			UIElement uiElement => uiElement,
			_ => throw new NotSupportedException($"Unsupported editor type for document hosting: {editor.GetType().FullName}")
		};

		_documentElementsByEditor[editor] = element;
		return element;
	}

	private LayoutDocumentPane? GetDocumentPane()
		=> DockingManager.Layout?.Descendents().OfType<LayoutDocumentPane>().FirstOrDefault();

	private void RemoveDocument(IEditorControl editor)
	{
		if (!_documentsByEditor.TryGetValue(editor, out LayoutDocument? document))
			return;

		document.Closing -= Document_Closing;
		document.IsSelectedChanged -= Document_IsSelectedChanged;

		_documentsByEditor.Remove(editor);
		_editorsByDocument.Remove(document);
		_documentElementsByEditor.Remove(editor);

		if (document.Parent is LayoutDocumentPane pane)
			pane.Children.Remove(document);
	}

	private void SynchronizeSelectedDocumentFromController()
	{
		if (_syncingTabSelection)
			return;

		_syncingDocumentSelection = true;

		try
		{
			if (_documentController.CurrentEditor is null || !_documentsByEditor.TryGetValue(_documentController.CurrentEditor, out LayoutDocument? document))
				return;

			document.IsSelected = true;
			document.IsActive = true;
		}
		finally
		{
			_syncingDocumentSelection = false;
		}
	}

	private void UpdateDocumentTitle(IEditorControl editor)
	{
		if (_documentsByEditor.TryGetValue(editor, out LayoutDocument? document))
			document.Title = _documentController.GetDocumentTitle(editor);
	}

	private static string CreateDocumentContentId(IEditorControl editor)
	{
		return string.IsNullOrWhiteSpace(editor.FilePath)
			? $"Document:{editor.GetHashCode():X8}"
			: $"Document:{editor.EditorType}:{editor.FilePath}";
	}

	private UIElement GetContentElement(StudioDockPane pane)
	{
		if (_contentElementsByKey.TryGetValue(pane.SerializationKey, out UIElement? existingElement))
			return existingElement;

		UIElement element = pane.Content;
		_contentElementsByKey[pane.SerializationKey] = element;
		return element;
	}

	private void Serializer_LayoutSerializationCallback(object? sender, LayoutSerializationCallbackEventArgs e)
	{
		if (e.Model is not LayoutContent layoutContent)
			return;

		if (e.Model is LayoutDocument)
		{
			e.Cancel = true;
			return;
		}

		if (!_panesByKey.TryGetValue(layoutContent.ContentId, out StudioDockPane? pane))
		{
			e.Cancel = true;
			return;
		}

		e.Content = GetContentElement(pane);
		layoutContent.Title = pane.Title;

		if (layoutContent is LayoutAnchorable anchorable)
			_anchorablesByKey[pane.SerializationKey] = anchorable;
	}

	private void DocumentController_FileOpened(object? sender, EventArgs e)
	{
		if (sender is not IEditorControl editor)
			return;

		EnsureDocument(editor);
		SynchronizeSelectedDocumentFromController();
	}

	private void DocumentController_EditorClosed(object? sender, EditorControlEventArgs e)
		=> RemoveDocument(e.Editor);

	private void DocumentController_EditorTitleChanged(object? sender, EditorControlEventArgs e)
		=> UpdateDocumentTitle(e.Editor);

	private void DocumentController_CurrentEditorChanged(object? sender, EventArgs e)
		=> SynchronizeSelectedDocumentFromController();

	private void Document_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
	{
		if (sender is not LayoutDocument document || !_editorsByDocument.TryGetValue(document, out IEditorControl? editor))
			return;

		if (_syncingDocumentSelection)
			return;

		e.Cancel = !_documentController.TryCloseEditor(editor);
	}

	private void Document_IsSelectedChanged(object? sender, EventArgs e)
	{
		if (_syncingDocumentSelection || sender is not LayoutDocument { IsSelected: true } document || !_editorsByDocument.TryGetValue(document, out IEditorControl? editor))
			return;

		ActivateDocumentEditor(editor);
	}

	private void DockingManager_ActiveContentChanged(object? sender, EventArgs e)
	{
		if (_syncingDocumentSelection || !TryGetEditorFromActiveContent(DockingManager.ActiveContent, out IEditorControl? editor))
			return;

		if (editor is null)
			return;

		ActivateDocumentEditor(editor);
	}

	private bool TryGetEditorFromActiveContent(object? activeContent, out IEditorControl? editor)
	{
		if (activeContent is LayoutDocument document && _editorsByDocument.TryGetValue(document, out editor))
			return true;

		if (activeContent is UIElement element)
		{
			foreach ((IEditorControl candidateEditor, UIElement candidateElement) in _documentElementsByEditor)
			{
				if (ReferenceEquals(candidateElement, element))
				{
					editor = candidateEditor;
					return true;
				}
			}
		}

		editor = null;
		return false;
	}

	private void ActivateDocumentEditor(IEditorControl editor)
	{
		_syncingTabSelection = true;

		try
		{
			_documentController.ActivateEditor(editor);
		}
		finally
		{
			_syncingTabSelection = false;
		}
	}
}

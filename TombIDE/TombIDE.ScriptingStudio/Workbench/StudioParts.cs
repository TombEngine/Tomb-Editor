using Nickelony.CodeKit.Documents.Views.Layout;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The parts of the window that F6 and Shift+F6 cycle the keyboard focus through, as Visual Studio Code does with Focus Next Part: the active editor, the side panes, the bottom
/// panes and the status bar, and back to the editor.
/// </summary>
/// <remarks>
/// <para>
/// The docking library has no such command, so the order is made here from where the groups of panes are on the screen: the groups left of the editor area from the top down, then
/// those on its right, then those under it from the left to the right. The group is the part, so the tabs of a group are one stop, and the stop is the tab in front. The status bar is
/// a part only while it is shown and holds a control that takes the focus. A press from a control that is in no part (the menu, the toolbars) goes to the first part.
/// </para>
/// </remarks>
internal sealed class StudioParts(StudioLayoutService layouts, DocumentSession documents, ProjectScope scope)
{
	/// <summary>
	/// Gets the parts that can take the focus now, in the order of the cycle.
	/// </summary>
	/// <returns>The parts; none before the window is built.</returns>
	public IReadOnlyList<StudioPart> GetParts()
	{
		if (layouts.Dock is not { } dock || scope.Content is not WorkbenchView view)
			return [];

		List<StudioPart> parts = [];
		EditorTab? tab = documents.Layout.ActiveTab;

		if (tab is not null)
			parts.Add(new StudioPart(StudioPartKind.Editor, "editor", DocumentSession.ContentOf(tab), () => FocusEditor(tab)));

		Rect editor = tab is not null && DocumentSession.ContentOf(tab) is FrameworkElement { IsVisible: true } content
			? content.TransformToAncestor(dock.Manager).TransformBounds(new Rect(content.RenderSize))
			: new Rect(dock.Manager.ActualWidth * 0.25, 0.0, dock.Manager.ActualWidth * 0.5, dock.Manager.ActualHeight * 0.6);

		var left = new List<DockedPaneGroup>();
		var right = new List<DockedPaneGroup>();
		var bottom = new List<DockedPaneGroup>();

		foreach (DockedPaneGroup group in dock.GetPaneGroups())
		{
			var center = new Point(group.Bounds.X + (group.Bounds.Width / 2.0), group.Bounds.Y + (group.Bounds.Height / 2.0));

			if (center.Y >= editor.Bottom)
				bottom.Add(group);
			else if (center.X < editor.Left)
				left.Add(group);
			else if (center.X > editor.Right)
				right.Add(group);
			else
				bottom.Add(group);
		}

		foreach (DockedPaneGroup group in left.OrderBy(static group => group.Bounds.Y).ThenBy(static group => group.Bounds.X))
			parts.Add(CreatePanePart(dock, StudioPartKind.Side, group));

		foreach (DockedPaneGroup group in right.OrderBy(static group => group.Bounds.Y).ThenBy(static group => group.Bounds.X))
			parts.Add(CreatePanePart(dock, StudioPartKind.Side, group));

		foreach (DockedPaneGroup group in bottom.OrderBy(static group => group.Bounds.X).ThenBy(static group => group.Bounds.Y))
			parts.Add(CreatePanePart(dock, StudioPartKind.Bottom, group));

		if (view.FindName("StatusBarHost") is ContentPresenter { IsVisible: true, Content: UIElement bar } && FindFocusable(bar) is { } target)
			parts.Add(new StudioPart(StudioPartKind.StatusBar, "statusBar", bar, () => target.Focus()));

		return parts;
	}

	/// <summary>
	/// Finds the part that holds the keyboard focus.
	/// </summary>
	/// <param name="parts">The parts of the cycle.</param>
	/// <returns>The index of the part, or -1 when the focus is in none of them.</returns>
	public static int IndexOfFocus(IReadOnlyList<StudioPart> parts)
	{
		for (DependencyObject? current = Keyboard.FocusedElement as DependencyObject; current is not null; current = GetParent(current))
		{
			for (int i = 0; i < parts.Count; i++)
			{
				if (ReferenceEquals(parts[i].Root, current))
					return i;
			}
		}

		return -1;
	}

	/// <summary>
	/// Moves the focus to the next part of the window.
	/// </summary>
	/// <returns><see langword="true"/> when a part took the focus.</returns>
	public bool FocusNext()
		=> Move(1);

	/// <summary>
	/// Moves the focus to the previous part of the window.
	/// </summary>
	/// <returns><see langword="true"/> when a part took the focus.</returns>
	public bool FocusPrevious()
		=> Move(-1);

	private bool Move(int step)
	{
		IReadOnlyList<StudioPart> parts = GetParts();

		if (parts.Count == 0)
			return false;

		int current = IndexOfFocus(parts);

		// From a place that is in no part the cycle starts at the first part, or at the last one going back.
		int next = current < 0 ? (step > 0 ? 0 : parts.Count - 1) : (current + step + parts.Count) % parts.Count;

		parts[next].Focus();

		return true;
	}

	private static StudioPart CreatePanePart(StudioDock dock, StudioPartKind kind, DockedPaneGroup group)
		=> new(kind, group.Id, group.Content, () => dock.FocusPane(group.Id));

	private static void FocusEditor(EditorTab tab)
	{
		if (DocumentSession.ViewOf(tab) is { } view)
			_ = view.Editor.TextArea.Focus();
		else
			_ = DocumentSession.ContentOf(tab).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
	}

	private static UIElement? FindFocusable(DependencyObject root)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is UIElement { Focusable: true, IsEnabled: true, IsVisible: true } element && KeyboardNavigation.GetIsTabStop(element))
				return element;

			if (FindFocusable(child) is { } inner)
				return inner;
		}

		return null;
	}

	private static DependencyObject? GetParent(DependencyObject child)
		=> child is Visual ? VisualTreeHelper.GetParent(child) ?? LogicalTreeHelper.GetParent(child) : LogicalTreeHelper.GetParent(child);
}

/// <summary>
/// A part of the window that the focus cycles through.
/// </summary>
/// <param name="Kind">What the part is.</param>
/// <param name="Id">The id of the pane, or <c>editor</c> or <c>statusBar</c>.</param>
/// <param name="Root">The element that holds the part; a focus inside it is a focus in the part.</param>
/// <param name="Focus">Moves the keyboard focus into the part.</param>
internal sealed record StudioPart(StudioPartKind Kind, string Id, UIElement? Root, Action Focus);

/// <summary>
/// The kinds of the parts of the window.
/// </summary>
internal enum StudioPartKind
{
	/// <summary>The active editor.</summary>
	Editor,

	/// <summary>A group of panes beside the editor area.</summary>
	Side,

	/// <summary>A group of panes under the editor area.</summary>
	Bottom,

	/// <summary>The status bar.</summary>
	StatusBar
}

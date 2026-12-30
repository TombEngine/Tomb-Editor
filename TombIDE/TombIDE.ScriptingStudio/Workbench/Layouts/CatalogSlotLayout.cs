using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// What a layout got for a language with no Script Catalog: its text, and what it takes to put the catalog back, so a layout that is saved from it keeps the shape it has for a
/// language that has a catalog.
/// </summary>
/// <param name="Panels">The text of the layout that the dock applies.</param>
/// <param name="Undo">What <see cref="CatalogSlotLayout.Restore"/> needs, or <see langword="null"/> when the layout was not changed.</param>
internal sealed record CatalogSlotRewrite(string Panels, CatalogSlotUndo? Undo);

/// <summary>
/// The place that the Script Catalog had in a layout before it was taken out, and what stood in it.
/// </summary>
internal sealed class CatalogSlotUndo
{
	/// <summary>
	/// Gets the way the layout was changed.
	/// </summary>
	public required CatalogSlotChange Change { get; init; }

	/// <summary>
	/// Gets the anchorable of the catalog as the layout had it.
	/// </summary>
	public required XElement Catalog { get; init; }

	/// <summary>
	/// Gets the anchorable of the Outline that the change removed (a hidden one), or <see langword="null"/>.
	/// </summary>
	public XElement? RemovedOutline { get; init; }

	/// <summary>
	/// Gets the id of the pane that held the catalog, or <see langword="null"/>. A pane has one when a hidden anchorable goes back to it.
	/// </summary>
	public string? PaneId { get; init; }

	/// <summary>
	/// Gets the content ids of the other anchorables of the pane that held the catalog.
	/// </summary>
	public IReadOnlyList<string> PaneSiblings { get; init; } = [];

	/// <summary>
	/// Gets the position of the catalog in its pane.
	/// </summary>
	public int Index { get; init; }

	/// <summary>
	/// Gets what can come back whole when nothing of the pane is left: the pane that held only the catalog, and what held only that pane, from the inside to the outside. It is empty when a pane of the program stood in the
	/// pane too.
	/// </summary>
	public IReadOnlyList<CatalogSlotBranch> Branches { get; init; } = [];
}

/// <summary>
/// A part of a layout that held the catalog and no other pane of the program.
/// </summary>
/// <param name="Element">The part as the layout had it, without the panes of extensions, which have a place of their own.</param>
/// <param name="Index">The position of the part in its parent.</param>
/// <param name="ParentName">The name of the parent.</param>
/// <param name="ParentOrientation">The orientation of the parent, or <see langword="null"/> when it has none.</param>
/// <param name="Siblings">The content ids of the other anchorables of the parent, which tell the parent again.</param>
/// <param name="IsOutermost">Whether the parent is a part of the layout that every layout has once, such as the root panel.</param>
/// <param name="IsBesideDocuments">Whether the parent also holds the documents, which tell the parent again when it has no other anchorables.</param>
internal sealed record CatalogSlotBranch(XElement Element, int Index, string ParentName, string? ParentOrientation, IReadOnlyList<string> Siblings, bool IsOutermost, bool IsBesideDocuments);

/// <summary>
/// The way <see cref="CatalogSlotLayout"/> changed a layout.
/// </summary>
internal enum CatalogSlotChange
{
	/// <summary>The catalog was taken out; the Outline stood elsewhere and stays there.</summary>
	CatalogRemoved,

	/// <summary>The Outline was not shown in the layout, so it took the slot of the catalog.</summary>
	OutlineInSlot
}

/// <summary>
/// Takes the Script Catalog out of a layout for a project whose language has no catalog.
/// </summary>
/// <remarks>
/// <para>
/// A language declares its catalogs in its engine profile; a profile without any has nothing for the pane to show, so the pane is never shown for it. The change is made on
/// the text of the layout when it is applied, so the built-in layouts, which are made once for every project, and the layouts that the user saved follow the language of the
/// project in the same way.
/// </para>
/// <para>
/// An Outline that is shown stays where it is: only the catalog goes, and a pane that held nothing else goes with it, so no empty column is left. An Outline that is not shown
/// (hidden, or not in the layout) takes the slot of the catalog: the anchorable of the catalog becomes the Outline, in the same group, at the same index and with the same size.
/// A user layout is kept for every project, so the layout that is saved from a dock that was changed here goes back to its shape with <see cref="Restore"/> first.
/// </para>
/// </remarks>
internal static class CatalogSlotLayout
{
	private const string ContentIdAttribute = "ContentId";
	private const string TitleAttribute = "Title";
	private const string AnchorableName = "LayoutAnchorable";
	private const string OrientationAttribute = "Orientation";
	private const string IdAttribute = "Id";
	private const string PreviousContainerAttribute = "PreviousContainerId";
	private const string PreviousIndexAttribute = "PreviousContainerIndex";
	private const string HiddenName = "Hidden";
	private const string RootPanelName = "RootPanel";
	private const string DocumentPaneName = "LayoutDocumentPane";
	private const string DocumentPaneGroupName = "LayoutDocumentPaneGroup";

	/// <summary>
	/// Takes the Script Catalog out of the text of a layout.
	/// </summary>
	/// <param name="panels">The text of the layout that the docking presenter wrote.</param>
	/// <param name="outlineTitle">The title of the Outline pane.</param>
	/// <returns>The changed text with what it takes to undo the change; the same text and no undo when the layout has no catalog or cannot be read.</returns>
	public static CatalogSlotRewrite ReplaceCatalogWithOutline(string panels, string outlineTitle)
	{
		XDocument document;

		try
		{
			document = XDocument.Parse(panels);
		}
		catch (XmlException)
		{
			return new CatalogSlotRewrite(panels, null);
		}

		if (FindPane(document, StudioPaneIds.ScriptCatalog) is not { Parent: { } pane } catalog)
			return new CatalogSlotRewrite(panels, null);

		XElement? outline = FindPane(document, StudioPaneIds.Outline);
		bool outlineIsShown = outline is not null && !IsHidden(outline);

		CatalogSlotUndo undo;

		if (outlineIsShown || IsHidden(catalog))
		{
			// A visible Outline stays where it is, and a catalog that was hidden is simply gone.
			undo = CreateRemovalUndo(catalog, pane);

			if (!IsHidden(catalog))
				MovePlaces(pane, undo.Index + 1, -1);

			Remove(catalog);
		}
		else
		{
			undo = new CatalogSlotUndo { Change = CatalogSlotChange.OutlineInSlot, Catalog = new XElement(catalog), RemovedOutline = outline is null ? null : new XElement(outline) };

			outline?.Remove();
			catalog.SetAttributeValue(ContentIdAttribute, StudioPaneIds.Outline);
			catalog.SetAttributeValue(TitleAttribute, outlineTitle);
		}

		return new CatalogSlotRewrite(Write(document), undo);
	}

	/// <summary>
	/// Makes the undo for a text that has no catalog, from a canonical text that has one: <see cref="Restore"/> then brings the catalog back where that text had it, or hidden
	/// when the dock has no such place.
	/// </summary>
	/// <param name="canonicalPanels">The text of the layout in force, as it is stored.</param>
	/// <param name="outlineTitle">The title of the Outline pane.</param>
	/// <returns>The undo, or <see langword="null"/> when the canonical text has no catalog either.</returns>
	public static CatalogSlotUndo? CreateUndo(string canonicalPanels, string outlineTitle)
	{
		CatalogSlotUndo? undo = ReplaceCatalogWithOutline(canonicalPanels, outlineTitle).Undo;

		// The Outline is already where it is in the dock that this undo serves, so it is never turned into the catalog: the catalog comes back hidden.
		return undo is { Change: CatalogSlotChange.OutlineInSlot } ? new CatalogSlotUndo { Change = CatalogSlotChange.CatalogRemoved, Catalog = undo.Catalog } : undo;
	}

	/// <summary>
	/// Puts the Script Catalog back into the text of a layout that was captured from a dock that <see cref="ReplaceCatalogWithOutline"/> changed.
	/// </summary>
	/// <param name="panels">The text that the dock captured.</param>
	/// <param name="undo">What the change returned.</param>
	/// <returns>The text with the catalog in the place it had; the catalog is hidden when its place is gone.</returns>
	public static string Restore(string panels, CatalogSlotUndo undo)
	{
		XDocument document;

		try
		{
			document = XDocument.Parse(panels);
		}
		catch (XmlException)
		{
			return panels;
		}

		if (FindPane(document, StudioPaneIds.ScriptCatalog) is not null)
			return panels;

		if (undo.Change == CatalogSlotChange.OutlineInSlot)
		{
			if (FindPane(document, StudioPaneIds.Outline) is { } outline)
			{
				// The Outline of this dock is the catalog of the layout, wherever the user moved it.
				outline.SetAttributeValue(ContentIdAttribute, StudioPaneIds.ScriptCatalog);
				outline.SetAttributeValue(TitleAttribute, (string?)undo.Catalog.Attribute(TitleAttribute));
			}
			else
			{
				AddHidden(document, new XElement(undo.Catalog));
			}

			if (undo.RemovedOutline is not null && FindPane(document, StudioPaneIds.Outline) is null)
				AddHidden(document, new XElement(undo.RemovedOutline));

			return Write(document);
		}

		if (!TryPutBack(document, undo))
			AddHidden(document, new XElement(undo.Catalog));

		return Write(document);
	}

	private static CatalogSlotUndo CreateRemovalUndo(XElement catalog, XElement pane)
	{
		var copy = new XElement(catalog);

		// One that was hidden comes back hidden.
		if (IsHidden(catalog))
			return new CatalogSlotUndo { Change = CatalogSlotChange.CatalogRemoved, Catalog = copy };

		string[] siblings = [.. ContentIds(pane).Where(static id => id != StudioPaneIds.ScriptCatalog)];

		return new CatalogSlotUndo
		{
			Change = CatalogSlotChange.CatalogRemoved,
			Catalog = copy,
			PaneId = (string?)pane.Attribute(IdAttribute),
			PaneSiblings = siblings,
			Index = IndexInParent(catalog),
			Branches = [.. FindBranches(pane)]
		};
	}

	// A pane of an extension can be gone when the catalog comes back, and a parent that held nothing else with it, so the search goes on to the outside until a pane of the program tells the parent.
	// It ends before a part that holds the documents, because that part stays in the layout and must not come back a second time.
	private static IEnumerable<CatalogSlotBranch> FindBranches(XElement pane)
	{
		for (XElement element = pane; element.Parent is { } parent && !HoldsDocuments(element) && OwnContentIds(element).All(static id => id == StudioPaneIds.ScriptCatalog); element = parent)
		{
			bool isOutermost = parent.Parent == parent.Document!.Root;
			string[] siblings = [.. parent.Elements().Where(child => child != element).SelectMany(ContentIds)];

			yield return new CatalogSlotBranch(WithoutExtensions(element), IndexInParent(element), parent.Name.LocalName, (string?)parent.Attribute(OrientationAttribute), siblings, isOutermost, HoldsDocuments(parent));

			if (isOutermost)
				yield break;
		}
	}

	private static bool HoldsDocuments(XElement element)
		=> element.DescendantsAndSelf().Any(static part => part.Name.LocalName is DocumentPaneName or DocumentPaneGroupName);

	private static XElement WithoutExtensions(XElement element)
	{
		var copy = new XElement(element);

		foreach (XElement anchorable in copy.Descendants(AnchorableName).Where(static anchorable => IsOfExtension(IdOf(anchorable))).ToArray())
			Remove(anchorable);

		return copy;
	}

	private static bool TryPutBack(XDocument document, CatalogSlotUndo undo)
	{
		// A pane of the program tells the place better than that of an extension, and one that is shown better than one that is hidden.
		XElement? pane = FindById(document, undo.PaneId) ?? document.Descendants(AnchorableName)
			.Where(anchorable => undo.PaneSiblings.Contains(IdOf(anchorable)))
			.OrderBy(static anchorable => IsOfExtension(IdOf(anchorable)))
			.ThenBy(IsHidden)
			.Select(FindContainer)
			.FirstOrDefault(static container => container is not null);

		if (pane is not null)
		{
			MovePlaces(pane, undo.Index, 1);
			InsertAt(pane, undo.Index, new XElement(undo.Catalog));

			return true;
		}

		foreach (CatalogSlotBranch branch in undo.Branches)
		{
			if (FindParent(document, branch) is not { } parent)
				continue;

			InsertAt(parent, branch.Index, new XElement(branch.Element));

			return true;
		}

		return false;
	}

	private static XElement? FindParent(XDocument document, CatalogSlotBranch branch)
	{
		// The root panel and the sides of the window are there once.
		if (branch.IsOutermost && document.Root!.Elements(branch.ParentName).FirstOrDefault(HasOrientation) is { } outermost)
			return outermost;

		IEnumerable<XElement> panels = document.Descendants().Where(static element => element.Name.LocalName is RootPanelName or "LayoutPanel" or "LayoutAnchorablePaneGroup" && !IsHidden(element));
		string[] own = [.. branch.Siblings.Where(static id => !IsOfExtension(id)).Order()];

		if (own.Length > 0)
		{
			// The panel is the one whose other anchorables are the ones it had. The user shows and hides the panes of extensions, so they do not count.
			panels = panels.Where(panel => OwnContentIds(panel).Order().SequenceEqual(own));
		}
		else
		{
			// Only the panes of extensions tell the panel, also those that are hidden there.
			XElement[] neighbors = [.. document.Descendants(AnchorableName).Where(anchorable => branch.Siblings.Contains(IdOf(anchorable))).Select(FindContainer).OfType<XElement>()];

			// With none of them left, the documents tell it: the innermost panel around them that has the orientation.
			if (neighbors.Length == 0)
				return branch.IsBesideDocuments ? panels.LastOrDefault(panel => HasOrientation(panel) && HoldsDocuments(panel)) : null;

			panels = panels.Where(panel => !OwnContentIds(panel).Any() && neighbors.All(neighbor => neighbor.Ancestors().Contains(panel)));
		}

		// The innermost one, if possible with the orientation that it had.
		return panels.OrderBy(HasOrientation).LastOrDefault();

		bool HasOrientation(XElement panel)
			=> (string?)panel.Attribute(OrientationAttribute) == branch.ParentOrientation;
	}

	// What holds an anchorable, or for a hidden one what held it, which the dock keeps for it.
	private static XElement? FindContainer(XElement anchorable)
		=> IsHidden(anchorable) ? FindById(anchorable.Document!, (string?)anchorable.Attribute(PreviousContainerAttribute)) : anchorable.Parent;

	private static XElement? FindById(XDocument document, string? id)
		=> id is null ? null : document.Descendants().FirstOrDefault(element => (string?)element.Attribute(IdAttribute) == id);

	// A hidden anchorable goes back to a position in its pane, which the catalog moves when it comes or goes before it.
	private static void MovePlaces(XElement pane, int first, int by)
	{
		if ((string?)pane.Attribute(IdAttribute) is not { } id)
			return;

		foreach (XElement anchorable in pane.Document!.Descendants(AnchorableName).Where(other => (string?)other.Attribute(PreviousContainerAttribute) == id))
		{
			if ((int?)anchorable.Attribute(PreviousIndexAttribute) is { } index && index >= first)
				anchorable.SetAttributeValue(PreviousIndexAttribute, index + by);
		}
	}

	private static int IndexInParent(XElement element)
		=> element.ElementsBeforeSelf().Count();

	private static void InsertAt(XElement parent, int index, XElement element)
	{
		List<XElement> children = [.. parent.Elements()];

		if (index >= children.Count)
			parent.Add(element);
		else
			children[index].AddBeforeSelf(element);
	}

	private static void AddHidden(XDocument document, XElement anchorable)
	{
		XElement root = document.Root!;
		XElement? hidden = root.Element(HiddenName);

		if (hidden is null)
		{
			hidden = new XElement(HiddenName);
			root.Add(hidden);
		}

		hidden.Add(anchorable);
	}

	// The catalog goes; a pane or a panel that it leaves with nothing in it goes too, unless another anchorable goes back there, such as a hidden one.
	private static void Remove(XElement anchorable)
	{
		XElement root = anchorable.AncestorsAndSelf().Last();
		XElement? parent = anchorable.Parent;

		anchorable.Remove();

		while (parent is not null && !parent.HasElements && parent.Name.LocalName is not "LayoutRoot" and not HiddenName and not RootPanelName && !IsPlaceOfOther(parent))
		{
			XElement? next = parent.Parent;

			parent.Remove();
			parent = next;
		}

		bool IsPlaceOfOther(XElement pane)
			=> (string?)pane.Attribute(IdAttribute) is { } id && root.Descendants(AnchorableName).Any(other => (string?)other.Attribute(PreviousContainerAttribute) == id);
	}

	private static IEnumerable<string> ContentIds(XElement element)
		=> element.DescendantsAndSelf(AnchorableName).Select(IdOf).Where(static id => id.Length > 0);

	private static IEnumerable<string> OwnContentIds(XElement element)
		=> ContentIds(element).Where(static id => !IsOfExtension(id));

	// The pane of an extension has the same id whether its extension runs or not.
	private static string IdOf(XElement anchorable)
		=> ExtensionPanelEntry.RemoveMark((string?)anchorable.Attribute(ContentIdAttribute) ?? string.Empty);

	private static bool IsOfExtension(string id)
		=> id.StartsWith(ExtensionPanelEntry.IdPrefix, StringComparison.Ordinal);

	private static bool IsHidden(XElement element)
		=> element.Ancestors().Any(static ancestor => ancestor.Name.LocalName == HiddenName);

	private static string Write(XDocument document)
		=> document.Declaration is null ? document.ToString() : document.Declaration + "\r\n" + document;

	private static XElement? FindPane(XDocument document, string paneId)
		=> document.Descendants().FirstOrDefault(element => element.Name.LocalName == AnchorableName && (string?)element.Attribute(ContentIdAttribute) == paneId);
}

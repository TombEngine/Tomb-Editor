using System.Linq;
using System.Xml.Linq;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// Gives the Outline the place of the Script Catalog in a layout, for a project whose language has no catalog.
/// </summary>
/// <remarks>
/// A language declares its catalogs in its engine profile; a profile without any has nothing for the pane to show, so the pane is never shown for it.
/// The change is made on the text of the layout when it is applied, so the built-in layouts, which are made once for every project, and the layouts that the
/// user saved follow the language of the project in the same way: the Outline anchorable that stood elsewhere goes, and the anchorable of the catalog becomes
/// the Outline, in the same group, at the same index and with the same size.
/// </remarks>
internal static class CatalogSlotLayout
{
	private const string ContentIdAttribute = "ContentId";
	private const string TitleAttribute = "Title";

	/// <summary>
	/// Replaces the Script Catalog in the text of a layout with the Outline.
	/// </summary>
	/// <param name="panels">The text of the layout that the docking presenter wrote.</param>
	/// <param name="outlineTitle">The title of the Outline pane.</param>
	/// <returns>The changed text, or <paramref name="panels"/> itself when the layout has no catalog or cannot be read.</returns>
	public static string ReplaceCatalogWithOutline(string panels, string outlineTitle)
	{
		XDocument document;

		try
		{
			document = XDocument.Parse(panels);
		}
		catch (System.Xml.XmlException)
		{
			return panels;
		}

		XElement? catalog = FindPane(document, StudioPaneIds.ScriptCatalog);

		if (catalog is null)
			return panels;

		// The Outline goes from where it stood, so it is in the layout once: in the slot of the catalog.
		FindPane(document, StudioPaneIds.Outline)?.Remove();

		catalog.SetAttributeValue(ContentIdAttribute, StudioPaneIds.Outline);
		catalog.SetAttributeValue(TitleAttribute, outlineTitle);

		return document.Declaration is null ? document.ToString() : document.Declaration + "\r\n" + document;
	}

	private static XElement? FindPane(XDocument document, string paneId)
		=> document.Descendants().FirstOrDefault(element => element.Name.LocalName == "LayoutAnchorable" && (string?)element.Attribute(ContentIdAttribute) == paneId);
}

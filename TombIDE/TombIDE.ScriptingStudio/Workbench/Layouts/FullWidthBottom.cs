using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// Gives a layout the arrangement of the WinForms studio: the bottom dock spans the full width of the window, under the left dock, the documents and the right dock.
/// </summary>
/// <remarks>
/// <para>
/// The docking presenter puts the bottom dock beside the documents only, so the left and right docks run the full height. The text of the layout is changed after the
/// presenter wrote it: the root becomes a vertical split of the row of the left dock, the documents and the right dock, and the bottom dock below it.
/// </para>
/// </remarks>
internal static class FullWidthBottom
{
	/// <summary>
	/// Moves the bottom dock out of the column of the documents to the root of the layout.
	/// </summary>
	/// <param name="panels">The text of the layout that the docking presenter wrote.</param>
	/// <returns>The changed text, or <paramref name="panels"/> itself when its shape is not the one the presenter writes.</returns>
	public static string Apply(string panels)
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

		XElement? root = document.Root?.Element("RootPanel");
		XElement? column = root?.Elements("LayoutPanel").FirstOrDefault(static panel => (string?)panel.Attribute("Orientation") == "Vertical" && panel.Elements("LayoutDocumentPaneGroup").Any() && panel.Elements("LayoutAnchorablePane").Any());

		if (root is null || column is null)
			return panels;

		if (column.Element("LayoutDocumentPaneGroup") is not { } documents)
			return panels;

		// Every pane of the column that is not the documents goes to the bottom dock; two or more panes stand side by side, so none is lost.
		XElement[] below = [.. column.Elements().Where(child => !ReferenceEquals(child, documents))];

		// A column with nothing below its documents has no bottom dock to move.
		if (below.Length == 0)
			return panels;

		XElement bottom = below.Length == 1 ? below[0] : new XElement("LayoutPanel", new XAttribute("Orientation", "Horizontal"), below);

		// The presenter adds an empty documents group at the end of the root; the one of the column is the real one.
		root.Elements("LayoutDocumentPaneGroup").Remove();

		var row = new XElement("LayoutPanel", new XAttribute("Orientation", "Horizontal"));

		foreach (XElement child in root.Elements().ToArray())
		{
			if (ReferenceEquals(child, column))
				row.Add(documents);
			else
				row.Add(child);
		}

		root.RemoveNodes();
		root.SetAttributeValue("Orientation", "Vertical");
		root.Add(row, bottom);

		return document.Declaration is null ? document.ToString() : document.Declaration + "\r\n" + document;
	}
}

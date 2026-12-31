using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// Reads and changes the panes of extensions in the text of a layout. The id of a pane that is hidden only because its extension does not run ends with <see cref="ExtensionPanelEntry.WaitingMark"/>.
/// </summary>
internal static class ExtensionPaneText
{
	/// <summary>
	/// Reads the panes of extensions that a layout names.
	/// </summary>
	/// <param name="panels">The text of the layout.</param>
	/// <returns>The panes in the order of the text, with their marks; none when the text cannot be read.</returns>
	public static IReadOnlyList<ExtensionPaneName> Read(string panels)
		=> TryParse(panels) is { } document ? [.. FindPanes(document).Select(static pane => new ExtensionPaneName((string)pane.Attribute("ContentId")!, (string?)pane.Attribute("Title")))] : [];

	/// <summary>
	/// Changes the ids of the panes of extensions.
	/// </summary>
	/// <param name="panels">The text of the layout.</param>
	/// <param name="change">Gets the new id for an id.</param>
	/// <returns>The changed text, or the same one when it names no pane of an extension.</returns>
	public static string ChangeIds(string panels, Func<string, string> change)
	{
		if (TryParse(panels) is not { } document || FindPanes(document).ToArray() is not { Length: > 0 } panes)
			return panels;

		foreach (XElement pane in panes)
			pane.SetAttributeValue("ContentId", change((string)pane.Attribute("ContentId")!));

		return document.ToString();
	}

	// Most layouts name none, and stay as they are.
	private static XDocument? TryParse(string panels)
	{
		if (!panels.Contains($"\"{ExtensionPanelEntry.IdPrefix}", StringComparison.Ordinal))
			return null;

		try
		{
			return XDocument.Parse(panels);
		}
		catch (XmlException)
		{
			return null;
		}
	}

	private static IEnumerable<XElement> FindPanes(XDocument document)
		=> document.Descendants("LayoutAnchorable").Where(static pane => ((string?)pane.Attribute("ContentId"))?.StartsWith(ExtensionPanelEntry.IdPrefix, StringComparison.Ordinal) == true);
}

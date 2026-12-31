using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Reads the text of a rendered element (a popup's content), so a test can say what the user would read in it.
/// </summary>
internal static class VisualText
{
	/// <summary>
	/// Collects the text of an element and its logical children, a space between the parts.
	/// </summary>
	/// <param name="root">The element, for example the content that the hover builds from Markdown.</param>
	/// <returns>The text.</returns>
	public static string Read(DependencyObject root)
	{
		StringBuilder text = new();

		Collect(root, text);

		return text.ToString();
	}

	private static void Collect(DependencyObject node, StringBuilder text)
	{
		switch (node)
		{
			case Run run:
				text.Append(run.Text);
				return;

			case TextBlock { Inlines.Count: 0 } block:
				text.Append(block.Text);
				return;

			case FlowDocumentScrollViewer { Document: { } document }:
				Collect(document, text);
				return;
		}

		foreach (object child in LogicalTreeHelper.GetChildren(node))
		{
			if (child is DependencyObject dependencyChild)
				Collect(dependencyChild, text);
		}

		text.Append(' ');
	}
}

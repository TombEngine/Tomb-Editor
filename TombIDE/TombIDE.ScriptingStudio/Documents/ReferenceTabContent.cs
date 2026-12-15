using System.Windows;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What a reference tab carries as its <c>Tag</c> (plan T18): the description view and the title the tab shows. A reference tab has no entry in
/// the document store, so closing it asks nothing.
/// </summary>
/// <param name="View">The view that shows the description.</param>
/// <param name="Title">The title of the tab, such as the name of the constant that was looked up.</param>
internal sealed record ReferenceTabContent(UIElement View, string Title);

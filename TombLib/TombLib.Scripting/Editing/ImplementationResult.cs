using Nickelony.CodeKit.LanguageFeatures.Navigation;
using System.Collections.Generic;

namespace TombLib.Scripting.Editing;

/// <summary>
/// What the search for the implementations of a name found, and whether the editor went to one.
/// </summary>
/// <param name="Locations">The implementations, in the order of the provider; empty when there are none or the language has no provider.</param>
/// <param name="Navigated">
/// Whether the editor moved to the only implementation. When it is <see langword="false"/> and <paramref name="Locations"/> is not empty, there are several
/// implementations, or the one could not be reached, so the application shows the list.
/// </param>
public sealed record ImplementationResult(IReadOnlyList<DefinitionLocation> Locations, bool Navigated)
{
	/// <summary>Gets the result of a search that found nothing.</summary>
	public static ImplementationResult None { get; } = new([], false);
}

namespace TombEditor.ExtensionHosting;

/// <summary>
/// An extension that failed while it started.
/// </summary>
/// <param name="Extension">The extension.</param>
/// <param name="Reason">What went wrong, for the user.</param>
public sealed record ExtensionFailure(FoundExtension Extension, string Reason);

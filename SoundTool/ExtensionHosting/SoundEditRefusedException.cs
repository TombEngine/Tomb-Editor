#nullable enable

using System;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// A change of an edit is not possible. It is thrown before the catalog changes.
/// </summary>
/// <param name="change">The index of the change in its edit.</param>
/// <param name="reason">Why, in the language of the user.</param>
internal sealed class SoundEditRefusedException(int change, string reason) : Exception(reason)
{
    /// <summary>Gets the index of the change in its edit.</summary>
    public int Change => change;
}

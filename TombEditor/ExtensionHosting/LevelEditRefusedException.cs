#nullable enable

using System;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// A change of an edit is not possible. It is thrown before the level changes.
/// </summary>
/// <param name="reason">Why, in the language of the user.</param>
internal sealed class LevelEditRefusedException(string reason) : Exception(reason)
{
    /// <summary>Gets or sets the index of the change in its edit.</summary>
    public int Change { get; set; }
}

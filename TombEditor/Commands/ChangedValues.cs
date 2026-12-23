#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands;

/// <summary>Collects the names of the values that an edit command changes, for the list of changed values that its answer carries.</summary>
internal static class ChangedValues
{
    /// <summary>Adds the name of a value when the value differs from the one the object has.</summary>
    /// <param name="changed">The names of the changed values.</param>
    /// <param name="name">The name of the value, as the argument names it.</param>
    /// <param name="differs">Whether the new value differs.</param>
    public static void AddIf(this List<string> changed, string name, bool differs)
    {
        if (differs)
            changed.Add(name);
    }
}

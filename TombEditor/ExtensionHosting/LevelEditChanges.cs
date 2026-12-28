#nullable enable

using System;
using System.Linq;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Goes through the changes of an edit.
/// </summary>
internal static class LevelEditChanges
{
    /// <summary>Checks the changes of a kind. A refusal gets the index of its change.</summary>
    /// <typeparam name="T">The kind.</typeparam>
    /// <param name="edit">The edit.</param>
    /// <param name="check">Checks a change.</param>
    public static void ForEach<T>(this LevelEdit edit, Action<T> check) where T : LevelChange
        => edit.ForEach<T>((change, _) => check(change));

    /// <inheritdoc cref="ForEach{T}(LevelEdit, Action{T})"/>
    public static void ForEach<T>(this LevelEdit edit, Action<T, int> check) where T : LevelChange
    {
        foreach ((int index, LevelChange change) in edit.Changes.Index())
        {
            if (change is not T meant)
                continue;

            try
            {
                check(meant, index);
            }
            catch (LevelEditRefusedException refusal)
            {
                refusal.Change = index;
                throw;
            }
        }
    }
}

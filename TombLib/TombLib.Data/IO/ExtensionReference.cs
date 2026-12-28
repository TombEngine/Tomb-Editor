#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.IO;

/// <summary>
/// A room or an object of a level that an extension names in its data. It is the instance itself while the level is open and a number in the file, so it stays right whatever number the room or the object gets.
/// </summary>
/// <remarks>
/// Some work puts another instance in the place of the one that is meant, such as turning a room. The reference knows them all in their order, and means the first one that the level has. So an undo that puts the old
/// instance back needs nothing more. Of several pieces of a cut one it takes the first, so a deleted piece is gone and does not mean another one.
/// </remarks>
public sealed class ExtensionReference
{
    private readonly IReadOnlyList<object> _instances;

    /// <summary>Refers to a room or an object.</summary>
    /// <param name="instance">The room or the object, or <see langword="null"/> for one that is gone.</param>
    public ExtensionReference(object? instance)
        : this(instance is null ? [] : (IReadOnlyList<object>)[instance])
    { }

    private ExtensionReference(IReadOnlyList<object> instances)
        => _instances = instances;

    /// <summary>Finds what is meant among what the level has.</summary>
    /// <typeparam name="T">The type of the rooms or the objects.</typeparam>
    /// <param name="present">Tells whether the level has a room or an object.</param>
    /// <returns>The room or the object, or <see langword="null"/> when the level has it no more.</returns>
    public T? Find<T>(Func<T, bool> present) where T : class
        => _instances.OfType<T>().FirstOrDefault(present);

    internal bool EndsWith(object instance)
        => _instances.Count > 0 && _instances[^1] == instance;

    internal ExtensionReference Follow(object old, object current)
        => EndsWith(old) && !_instances.Contains(current) ? new([.. _instances, current]) : this;
}

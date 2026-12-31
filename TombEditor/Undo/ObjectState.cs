#nullable enable

using System;
using System.Collections.Generic;

namespace TombEditor;

/// <summary>
/// The values of one object at one moment, as a capture of <see cref="ObjectStateCaptures"/> read them.
/// </summary>
public abstract class ObjectState
{
    /// <summary>Reads values of an object.</summary>
    /// <typeparam name="TValues">The type of the values, such as a tuple, which is compared by value.</typeparam>
    /// <param name="read">Reads the values.</param>
    /// <param name="write">Writes the values back.</param>
    /// <param name="comparer">Compares the values, or <see langword="null"/> for the comparison of their type.</param>
    /// <returns>The state, with the values as they are now.</returns>
    public static ObjectState Read<TValues>(Func<TValues> read, Action<TValues> write, IEqualityComparer<TValues>? comparer = null)
        => new State<TValues>(read(), write, comparer ?? EqualityComparer<TValues>.Default);

    /// <summary>Writes the values back to the object.</summary>
    public abstract void Restore();

    /// <summary>Compares the values with those of another state of the same object.</summary>
    /// <param name="other">The other state, of the same capture.</param>
    /// <returns><see langword="true"/> when both hold the same values.</returns>
    public abstract bool IsSameAs(ObjectState other);

    private sealed class State<TValues>(TValues values, Action<TValues> write, IEqualityComparer<TValues> comparer) : ObjectState
    {
        private readonly TValues _values = values;

        public override void Restore()
            => write(_values);

        public override bool IsSameAs(ObjectState other)
            => other is State<TValues> same && comparer.Equals(_values, same._values);
    }
}

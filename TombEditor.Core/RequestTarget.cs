using System;

namespace TombEditor;

/// <summary>
/// The view that carries out the requests of a request service of the editor: the last one attached, or none. A request service forwards each request to <see cref="Current"/>
/// and drops it while no view is attached.
/// </summary>
/// <typeparam name="T">The requests that the view carries out.</typeparam>
internal sealed class RequestTarget<T> where T : class
{
    /// <summary>Gets the view that is attached, or <see langword="null"/>.</summary>
    public T? Current { get; private set; }

    /// <summary>Attaches a view in place of the one attached before.</summary>
    /// <param name="target">The view.</param>
    /// <returns>An attachment whose disposal detaches the view, unless another view attached since.</returns>
    public IDisposable Attach(T target)
    {
        Current = target;

        return new Attachment(this, target);
    }

    private sealed class Attachment(RequestTarget<T> owner, T target) : IDisposable
    {
        public void Dispose()
        {
            if (ReferenceEquals(owner.Current, target))
                owner.Current = null;
        }
    }
}

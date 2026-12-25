using System;
using System.Collections.Generic;
using TombLib;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Viewport;

/// <summary>The reader of the 3D view of the program (one instance): it reads the 3D view that is attached, the last one to attach, and finds nothing while none is.</summary>
public sealed class ViewReader : IViewReader
{
    private readonly RequestTarget<IViewReader> _view = new();

    /// <summary>Makes a 3D view the one that is read, in place of the one attached before.</summary>
    /// <param name="view">The view.</param>
    /// <returns>An attachment whose disposal detaches the view, unless another view attached since.</returns>
    public IDisposable Attach(IViewReader view)
        => _view.Attach(view);

    /// <inheritdoc/>
    public ViewFrame? Read()
        => _view.Current?.Read();

    /// <inheritdoc/>
    public ViewHit Pick(Ray ray)
        => _view.Current?.Pick(ray) ?? default;

    /// <inheritdoc/>
    public ViewFaceHit? PickFace(Ray ray)
        => _view.Current?.PickFace(ray);

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">No view is attached.</exception>
    public ImageC Draw(IRhiDevice device, int width, int height, IReadOnlyList<ViewMark> marks)
        => (_view.Current ?? throw new InvalidOperationException("No 3D view is attached.")).Draw(device, width, height, marks);
}

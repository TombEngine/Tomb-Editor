#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Places pictures on texture pages of one size, each on the first page where it fits, and opens a new page when it fits on none.
/// </summary>
internal sealed class PagePacker
{
    private readonly VectorInt2 _pageSize;
    private readonly List<RectPacker> _pages = [];

    /// <summary>Starts with no pages.</summary>
    /// <param name="pageSize">The size of a page, in pixels.</param>
    public PagePacker(VectorInt2 pageSize)
        => _pageSize = pageSize;

    /// <summary>Gets the number of pages opened so far.</summary>
    public int PageCount
        => _pages.Count;

    /// <summary>Places a picture on the first page where it fits, or on a new page.</summary>
    /// <param name="size">The size of the picture with its padding, in pixels.</param>
    /// <returns>The index of the page and the top left corner of the picture on it.</returns>
    /// <exception cref="InvalidOperationException">The picture is larger than a page.</exception>
    public (int Page, VectorInt2 Position) Add(VectorInt2 size)
    {
        for (int page = 0; page < _pages.Count; page++)
        {
            VectorInt2? position = _pages[page].TryAdd(size);

            if (position.HasValue)
                return (page, position.Value);
        }

        var packer = new RectPackerTree(_pageSize);
        _pages.Add(packer);

        VectorInt2 newPosition = packer.TryAdd(size) ?? throw new InvalidOperationException("A picture is larger than a texture page.");
        return (_pages.Count - 1, newPosition);
    }
}

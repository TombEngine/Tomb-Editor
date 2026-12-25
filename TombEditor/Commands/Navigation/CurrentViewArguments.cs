#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.Navigation;

/// <summary>How the places of <c>view.current</c> are counted.</summary>
public enum ViewPointUnit
{
    /// <summary>Parts of the width and the height, from 0 to 1.</summary>
    Part,

    /// <summary>Pixels of the picture that <c>view.current</c> attaches.</summary>
    Picture,

    /// <summary>Pixels of the 3D view.</summary>
    View
}

/// <summary>A place in the view.</summary>
/// <param name="X">The place from the left.</param>
/// <param name="Y">The place from the top.</param>
public sealed record ViewPoint(
    [property: Description("The place from the left edge.")] float X,
    [property: Description("The place from the top edge.")] float Y);

/// <summary>The arguments of <c>view.current</c>.</summary>
/// <param name="Points">Places to ask about.</param>
/// <param name="PointsIn">How the places are counted.</param>
/// <param name="Faces">The most faces to list.</param>
/// <param name="Picture">Whether to attach a picture.</param>
/// <param name="Mark">Whether to mark the places in the picture.</param>
public sealed record CurrentViewArguments(
    [property: Description("Places in the view to ask about besides the middle and the pointer, at most 16, for example what you saw in the picture. Each is answered in points, in the same order.")] IReadOnlyList<ViewPoint>? Points = null,
    [property: Description("How points are counted: part (from 0 to 1 of the width and the height, 0.5 and 0.5 is the middle; the default), picture (pixels of the picture that picture attaches, whose size is in the answer) or view (pixels of the 3D view).")] ViewPointUnit PointsIn = ViewPointUnit.Part,
    [property: Description("How many of the faces that fill the view to list, the largest first, from 0 to 20; 8 by default.")] int Faces = 8,
    [property: Description("Whether to attach a picture of the view as a PNG image: the same camera, mode, options and selection, drawn offscreen, at most 1024 pixels on its longer side. Off by default: the numbers name the face exactly, the picture helps to judge how it looks.")] bool Picture = false,
    [property: Description("Whether the picture marks the places with a cross and a word: middle, pointer, rest (where the pointer rested last) and 1, 2 and so on for points. On by default.")] bool Mark = true);

/// <summary>The answer of <c>view.current</c> together with its picture.</summary>
/// <param name="Result">The answer.</param>
/// <param name="Png">The picture as a PNG file, or <see langword="null"/> when none was asked for.</param>
public sealed record CurrentViewAnswer(CurrentViewResult Result, ReadOnlyMemory<byte>? Png);

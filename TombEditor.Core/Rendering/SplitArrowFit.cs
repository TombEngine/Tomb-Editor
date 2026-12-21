namespace TombEditor.Rendering;

/// <summary>How the selection arrow of a half of a split floor or ceiling fills the half.</summary>
internal enum SplitArrowFit
{
    /// <summary>The whole picture is mapped onto the triangle: the corners of the picture at the half's corners stay there, and the far corner moves to the middle of the diagonal.</summary>
    Triangle,

    /// <summary>
    /// The picture keeps its shape and its direction in a small square inside the half, placed where it marks what moves: in the corner it moves, in the middle of the side it tilts
    /// (<see cref="SplitArrowPictures.GetSquare"/>); the rest of the half is plain.
    /// </summary>
    Unstretched
}

namespace TombEditor.Rendering;

/// <summary>How the selection arrow of a half of a split floor or ceiling fills the half. The editor draws <see cref="Unstretched"/>; <see cref="Triangle"/> is kept for comparison in tests.</summary>
internal enum SplitArrowFit
{
    /// <summary>The earlier fit: the whole picture is mapped onto the triangle: the corners of the picture at the half's corners stay there, and the far corner moves to the middle of the diagonal.</summary>
    Triangle,

    /// <summary>
    /// The editor's fit. The picture keeps its shape and its direction in a small square inside the half, placed where it marks what moves: in the corner it moves, in the middle of the side it tilts
    /// (<see cref="SplitArrowPictures.GetSquare"/>); the rest of the half is plain.
    /// </summary>
    Unstretched
}

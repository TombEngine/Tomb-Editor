namespace TombEditor.Rendering;

/// <summary>How the selection arrow of a half of a split floor or ceiling fills the half.</summary>
internal enum SplitArrowFit
{
    /// <summary>The whole picture is mapped onto the triangle: the corners of the picture at the half's corners stay there, and the far corner moves to the middle of the diagonal.</summary>
    Triangle,

    /// <summary>The picture keeps its shape in the largest square in the half, the half-size square at the half's corner away from the diagonal; the rest of the half is plain.</summary>
    CornerSquare
}

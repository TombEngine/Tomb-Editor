namespace TombEditor.Settings;

/// <summary>
/// The tool that a mode of the editor had last, with its options, so the mode opens with it again.
/// </summary>
/// <param name="Tool">The tool.</param>
/// <param name="TextureUVFixer">Whether the tool keeps the texture coordinates of the faces that it changes.</param>
/// <param name="GridSize">The size of the grid of the grid paint tool.</param>
public sealed record ToolState(EditorToolType Tool, bool TextureUVFixer, PaintGridSize GridSize)
{
    /// <summary>
    /// Gets the state of a tool of the editor.
    /// </summary>
    /// <param name="tool">The tool.</param>
    /// <returns>The state.</returns>
    public static ToolState From(EditorTool tool)
        => new(tool.Tool, tool.TextureUVFixer, tool.GridSize);

    /// <summary>
    /// Makes a tool of the editor with this state.
    /// </summary>
    /// <returns>A new tool.</returns>
    public EditorTool ToTool()
        => new() { Tool = Tool, TextureUVFixer = TextureUVFixer, GridSize = GridSize };
}

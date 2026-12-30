using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// A tool that an extension has added. There is one instance for each tool, so two are the same tool when they are the same instance.
/// </summary>
/// <param name="extensionId">The id of the extension.</param>
/// <param name="extension">The name of the extension, which the user sees.</param>
/// <param name="tool">What the extension says about the tool.</param>
public sealed class ExtensionTool(string extensionId, string extension, LevelTool tool)
{
    private volatile ToolShape? _shape = tool.Shape;

    /// <summary>Gets the id of the extension.</summary>
    public string ExtensionId => extensionId;

    /// <summary>Gets the name of the extension, which the user sees.</summary>
    public string Extension => extension;

    /// <summary>Gets what the extension says about the tool.</summary>
    public LevelTool Tool => tool;

    /// <summary>Gets or sets the shape that the tool has now, from any thread.</summary>
    public ToolShape? Shape
    {
        get => _shape;
        set => _shape = value;
    }
}
